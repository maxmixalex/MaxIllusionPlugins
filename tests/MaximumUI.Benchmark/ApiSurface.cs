using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using MaximumUI;

// Deterministic public/protected metadata inventory. Internal implementation
// details and compiler-generated private members are deliberately excluded.
internal static class ApiSurface {
    internal static void Write(string path) {
        var lines = new List<string>();
        Assembly assembly = typeof(Widget).Assembly;
        lines.Add("ASSEMBLY " + assembly.GetName().Name + " " + assembly.GetName().Version);
        foreach (Type type in assembly.GetExportedTypes().OrderBy(t => t.FullName, StringComparer.Ordinal)) {
            lines.Add("TYPE " + TypeName(type) + " " + type.Attributes + " BASE " + TypeName(type.BaseType));
            foreach (Type item in type.GetInterfaces().OrderBy(TypeName, StringComparer.Ordinal))
                lines.Add("INTERFACE " + TypeName(type) + " " + TypeName(item));
            AddGeneric(lines, TypeName(type), type.GetGenericArguments());
            const BindingFlags flags = BindingFlags.DeclaredOnly | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
            foreach (FieldInfo field in type.GetFields(flags)) {
                if (!(field.IsPublic || field.IsFamily || field.IsFamilyOrAssembly)) continue;
                lines.Add("FIELD " + TypeName(type) + "." + field.Name + " " + field.Attributes + " " + TypeName(field.FieldType) +
                    (field.IsLiteral ? " = " + Value(field.GetRawConstantValue()) : ""));
            }
            foreach (MethodBase method in type.GetMethods(flags).Cast<MethodBase>().Concat(type.GetConstructors(flags))) {
                if (!(method.IsPublic || method.IsFamily || method.IsFamilyOrAssembly)) continue;
                MethodInfo info = method as MethodInfo;
                string owner = TypeName(type) + "." + method.Name;
                string signature = owner + "(" + string.Join(",", method.GetParameters().Select(Parameter)) + ")";
                lines.Add("METHOD " + signature + " " + method.Attributes + " " + method.CallingConvention +
                    (info == null ? "" : " RETURNS " + TypeName(info.ReturnType) + Modifiers(info.ReturnParameter)));
                if (info != null) AddGeneric(lines, signature, info.GetGenericArguments());
            }
            foreach (PropertyInfo property in type.GetProperties(flags)) {
                if (!property.GetAccessors(true).Any(m => m.IsPublic || m.IsFamily || m.IsFamilyOrAssembly)) continue;
                lines.Add("PROPERTY " + TypeName(type) + "." + property.Name + " " + TypeName(property.PropertyType) +
                    "(" + string.Join(",", property.GetIndexParameters().Select(Parameter)) + ") " + property.Attributes);
            }
            foreach (EventInfo item in type.GetEvents(flags)) {
                MethodInfo add = item.GetAddMethod(true);
                if (add != null && (add.IsPublic || add.IsFamily || add.IsFamilyOrAssembly))
                    lines.Add("EVENT " + TypeName(type) + "." + item.Name + " " + TypeName(item.EventHandlerType) + " " + item.Attributes);
            }
        }
        lines.Sort(StringComparer.Ordinal);
        if (path == null) foreach (string line in lines) Console.WriteLine(line);
        else {
            File.WriteAllLines(path, lines);
            Console.WriteLine("API metadata: " + lines.Count + " lines -> " + path);
        }
    }

    private static string Parameter(ParameterInfo value) {
        return TypeName(value.ParameterType) + " " + value.Name + " " + value.Attributes + Modifiers(value) +
            (value.HasDefaultValue ? " = " + Value(value.RawDefaultValue) : "");
    }

    private static string Modifiers(ParameterInfo value) {
        return " required[" + string.Join(",", value.GetRequiredCustomModifiers().Select(TypeName)) +
            "] optional[" + string.Join(",", value.GetOptionalCustomModifiers().Select(TypeName)) + "]";
    }

    private static void AddGeneric(List<string> lines, string owner, Type[] arguments) {
        foreach (Type arg in arguments) {
            if (!arg.IsGenericParameter) continue;
            lines.Add("GENERIC " + owner + " " + arg.GenericParameterPosition + " " + arg.Name + " " + arg.GenericParameterAttributes +
                " : " + string.Join(",", arg.GetGenericParameterConstraints().Select(TypeName).OrderBy(x => x, StringComparer.Ordinal)));
        }
    }

    private static string TypeName(Type type) {
        if (type == null) return "<null>";
        if (type.IsByRef) return TypeName(type.GetElementType()) + "&";
        if (type.IsPointer) return TypeName(type.GetElementType()) + "*";
        if (type.IsArray) return TypeName(type.GetElementType()) + "[" + new string(',', type.GetArrayRank() - 1) + "]";
        if (type.IsGenericParameter) return (type.DeclaringMethod == null ? "!" : "!!") + type.GenericParameterPosition;
        if (!type.IsGenericType) return type.FullName;
        return type.GetGenericTypeDefinition().FullName + "<" + string.Join(",", type.GetGenericArguments().Select(TypeName)) + ">";
    }

    private static string Value(object value) {
        if (value == null) return "null";
        string text = value as string;
        if (text != null) return "\"" + text.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "\\r") + "\"";
        return Convert.ToString(value, CultureInfo.InvariantCulture);
    }
}
