using System;
using HSControl;

internal static class AibuDriverRegression
{
    private static int assertions;
    private static void Check(bool condition, string message) {
        assertions++;
        if (!condition)
            throw new InvalidOperationException("HSControl Aibu: " + message);
    }

    internal static void RunAll() {
        var scene = new HSceneProc();
        var flags = new HFlag { mode = 0, nowAnimStateName = "M_Idle" };
        var driver = new HSControlAibuDriver();

        // Idle is never a licence to create an artificial hand drag.
        for (int i = 0; i < 300; i++)
            Check(!driver.Tick(scene, flags, .97f, .016f),
                "idle scene without an actual hand has no synthetic caress");
        Check(scene.hand.action == 0 && flags.dragStarts == 0 &&
              flags.dragFinishes == 0 && flags.femaleGaugeCalls == 0,
              "native hand and gauge are untouched in idle");

        // Native gameplay starts a real caress: assistant only changes speed.
        scene.hand.action = 1;
        scene.hand.actionUseItem = 2;
        Check(driver.Tick(scene, flags, .4f, .016f) &&
              driver.Running && Math.Abs(flags.speed - .4f) < .0001f,
            "native Aibu interaction accepts speed assistance");
        flags.nowAnimStateName = "M_Loop";
        Check(HSControlActionRules.ShouldTickAutoCaress(true, false, false,
                0, "M_Loop"), "native M_Loop continues without fake ownership");
        for (int i = 0; i < 140; i++)
            Check(driver.Tick(scene, flags, .7f, .016f),
                "continuous native caress is not restarted by HSControl");
        Check(scene.hand.action == 1 && scene.hand.actionUseItem == 2 &&
              flags.dragStarts == 0 && flags.dragFinishes == 0 &&
              flags.femaleGaugeCalls == 0,
            "no synthetic DragStart, FinishDrag, item writes or gauge injection");

        // Click another body region. HSControl must NEVER clear the native
        // hand, restore actionUseItem, or seize the pointer afterward.
        UnityEngine.Input.PrimaryDown = true;
        Check(!driver.Tick(scene, flags, .6f, .016f) && !driver.Running &&
              scene.hand.action == 1 && scene.hand.actionUseItem == 2,
            "mouse press yields without cancelling the game's drag");
        scene.hand.actionUseItem = 1;
        UnityEngine.Input.PrimaryDown = false;
        Check(driver.Tick(scene, flags, .3f, .016f) &&
              scene.hand.actionUseItem == 1 &&
              flags.dragStarts == 0 && flags.dragFinishes == 0,
            "newly clicked part remains the game's own native selection");

        scene.hand1.action = 1;
        Check(!driver.Tick(scene, flags, .4f, .016f) &&
              scene.hand.action == 1 && scene.hand1.action == 1,
            "secondary hand owns input without forced stop");
        scene.hand1.action = 0;

        flags.gaugeFemale = 100f;
        Check(driver.Tick(scene, flags, .3f, .016f) &&
              driver.TakeCompleted() && !driver.TakeCompleted(),
            "female finish signal occurs once on native completed gauge");
        for (int i = 0; i < 25; i++)
            driver.Tick(scene, flags, .3f, .016f);
        Check(!driver.TakeCompleted(), "full gauge cannot repeatedly restart finish");
        flags.gaugeFemale = 20f;
        Check(driver.Tick(scene, flags, .3f, .016f), "gauge recovery rearms finish");
        flags.gaugeFemale = 100f;
        Check(driver.Tick(scene, flags, .3f, .016f) &&
              driver.TakeCompleted(), "next native cycle may finish once");

        flags.nowAnimStateName = "Orgasm_Loop";
        Check(!HSControlActionRules.ShouldTickAutoCaress(true, true, true,
                0, flags.nowAnimStateName) &&
              !driver.Tick(scene, flags, .3f, .016f) && !driver.Running,
            "terminal state releases assistance without native FinishDrag");
        driver.Clear(scene);
        Check(scene.hand.action == 1 && scene.hand.actionUseItem == 1 &&
              flags.dragStarts == 0 && flags.dragFinishes == 0 &&
              flags.femaleGaugeCalls == 0,
            "cleanup leaves game-owned hand, body part and gauge unchanged");
        Console.WriteLine("HSControl cooperative native Aibu assertions passed: " + assertions);
    }
}
