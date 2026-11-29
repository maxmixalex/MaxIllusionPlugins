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

        scene.hand.useAreaItems = new TestArea[0];
        for (int i = 0; i < 150; i++)
            Check(!driver.Tick(scene, flags, .7f, .016f),
                "no native body-part target cannot create a drag");
        Check(flags.dragStarts == 0 && scene.hand.action == 0 &&
              flags.femaleGaugeCalls == 0, "no target/no fake gauge");

        scene.hand.useAreaItems =
            new[] { new TestArea { idUse = 2, kindTouch = 3 } };
        Check(driver.Tick(scene, flags, .4f, .016f) &&
              driver.Running && scene.hand.action == 1 &&
              scene.hand.actionUseItem == 2 && flags.dragStarts == 1,
            "one valid native Aibu contact starts only one segment");
        flags.nowAnimStateName = "M_Loop";
        for (int i = 0; i < 120; i++)
            Check(driver.Tick(scene, flags, .4f, .016f),
                "Aibu keeps moving through native loop");
        Check(flags.dragStarts == 1 && flags.dragFinishes == 0 &&
              scene.hand.action == 1 && flags.gaugeFemale < 25f,
            "no periodic restart or 5x gauge acceleration");

        UnityEngine.Input.PrimaryDown = true;
        Check(!driver.Tick(scene, flags, .4f, .016f) &&
              !driver.Running && scene.hand.action == 0 &&
              flags.dragFinishes == 1, "manual click releases synthetic drag once");
        for (int i = 0; i < 100; i++)
            Check(!driver.Tick(scene, flags, .4f, .016f),
                "held mouse cannot be recaptured");
        UnityEngine.Input.PrimaryDown = false;
        scene.hand.action = 1;
        scene.hand.actionUseItem = 1;
        Check(driver.Tick(scene, flags, .5f, .016f) &&
              scene.hand.actionUseItem == 1 &&
              flags.dragStarts == 1 && flags.dragFinishes == 1,
            "human's selected new body part is not overwritten");
        scene.hand.action = 0;
        flags.nowAnimStateName = "M_Idle";
        bool renewed = false;
        for (int i = 0; i < 100; i++)
            if (driver.Tick(scene, flags, .4f, .016f)) {
                renewed = true; break;
            }
        Check(renewed && flags.dragStarts == 2 &&
              scene.hand.actionUseItem == 2,
            "automation can resume after input cooldown");
        flags.gaugeFemale = 100f;
        Check(driver.Tick(scene, flags, .4f, .016f) &&
              driver.TakeCompleted() && !driver.TakeCompleted(),
            "reaching real female gauge raises one finish event");
        for (int i = 0; i < 80; i++)
            driver.Tick(scene, flags, .4f, .016f);
        Check(!driver.TakeCompleted(), "completion not repeatedly issued");
        flags.nowAnimStateName = "Orgasm_Loop";
        Check(!driver.Tick(scene, flags, .4f, .016f) &&
              !driver.Running, "terminal animation releases ownership");
        driver.Clear(scene);
        Check(flags.dragFinishes == 2 &&
              scene.hand.action == 0,
            "native cleanup finishes only our own drag");
        Console.WriteLine("HSControl Aibu interaction regression assertions: " + assertions);
    }
}
