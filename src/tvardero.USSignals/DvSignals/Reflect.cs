using System.Reflection;

namespace tvardero.USSignals.DvSignals;

/// <summary>Access to the game and DV Signals, which the mod cannot compile against.</summary>
internal static class Reflect
{
    public const BindingFlags STATIC = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
    public const BindingFlags INSTANCE = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

    public static Type Find(string name) =>
        AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(name)).FirstOrDefault(t => t != null)
        ?? throw new TypeLoadException($"{name} not found. Is DV Signals installed and enabled?");

    /// <summary>For game types whose namespace we cannot look up without the game's files.</summary>
    public static Type? FindByName(string name) =>
        AppDomain.CurrentDomain.GetAssemblies()
                 .Where(a => a.GetName().Name.StartsWith("DV") || a.GetName().Name.StartsWith("Assembly-CSharp"))
                 .SelectMany(a => a.GetTypes())
                 .FirstOrDefault(t => t.Name == name);

    /// <summary>Reads a property or a field, or calls a method that needs no arguments.</summary>
    public static object? Get(this object target, string name) => Get(target.GetType(), target, name);

    public static object? GetStatic(Type type, string name) => Get(type, null, name);

    public static void Set(this object target, string field, object value) =>
        Member(target.GetType(), t => t.GetField(field, INSTANCE | BindingFlags.DeclaredOnly), field).SetValue(target, value);

    private static object? Get(Type type, object? target, string name)
    {
        var flags = (target == null ? STATIC : INSTANCE) | BindingFlags.DeclaredOnly;
        var member = Member<MemberInfo>(type,
            t => (MemberInfo?)t.GetProperty(name, flags)
                 ?? (MemberInfo?)t.GetField(name, flags)
                 ?? t.GetMethods(flags).FirstOrDefault(m => m.Name == name && m.GetParameters().All(p => p.IsOptional)),
            name);

        return member switch
        {
            PropertyInfo property => property.GetValue(target),
            FieldInfo field => field.GetValue(target),
            _ => ((MethodInfo)member).Invoke(target, ((MethodInfo)member).GetParameters().Select(p => p.DefaultValue).ToArray()),
        };
    }

    /// <summary>Looks in the type and then in its base types, private members included.</summary>
    private static T Member<T>(Type type, Func<Type, T?> find, string name) where T : MemberInfo
    {
        for (var current = type; current != null; current = current.BaseType)
        {
            if (find(current) is { } member) return member;
        }

        throw new MissingMemberException(type.FullName, name);
    }
}
