// Static compatibility check. No game code runs and no assemblies are written.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Cecil;

if (args.Length < 3) {
    Console.Error.WriteLine("BuildCheck StatsTooltip.dll PHLShield.png <Managed> [<Managed>...]");
    return 2;
}
var problems = new HashSet<string>();
foreach (string path in args.Skip(2)) {
    using var resolver = new DefaultAssemblyResolver();
    foreach (var dir in resolver.GetSearchDirectories()) resolver.RemoveSearchDirectory(dir);
    resolver.AddSearchDirectory(Path.GetFullPath(path));
    using var dll = ModuleDefinition.ReadModule(args[0], new ReaderParameters { AssemblyResolver = resolver });
    var references = dll.AssemblyReferences.Where(a => !a.Name.StartsWith("System") &&
        a.Name is not "mscorlib" and not "netstandard").ToArray();
    var files = new HashSet<string>(references.Select(a => a.Name));
    string label = Path.GetFileName(Path.TrimEndingDirectorySeparator(path));
    void Fail(string s) => problems.Add(label + "  " + s);
    foreach (var reference in references) {
        string file = Path.GetFullPath(Path.Combine(path, reference.Name + ".dll"));
        if (!File.Exists(file) ||
            !string.Equals(Path.GetFullPath(resolver.Resolve(reference).MainModule.FileName), file,
                           StringComparison.OrdinalIgnoreCase)) Fail("Missing local reference " + reference.Name);
    }
    var names = dll.GetTypes().Select(t => t.Name).ToArray();
    if (names.Any(n => n.StartsWith("PracticeEvents") || n.StartsWith("PracticeBoxTest")
        || n.StartsWith("PracticeProbe") || n.StartsWith("PracticePhysics") || n.StartsWith("SequenceStudy")))
        Fail("Instrumented QA copy");
    // Catch an old DLL or a restored copy of the comparison exporter before release.
    var strings = dll.GetTypes().SelectMany(t => t.Methods).Where(m => m.HasBody)
        .SelectMany(m => m.Body.Instructions).Select(i => i.Operand).OfType<string>()
        .ToHashSet(StringComparer.Ordinal);
    if (names.Contains("GameStatsExport") || strings.Any(s =>
        s.EndsWith("_gamestats.json", StringComparison.OrdinalIgnoreCase) ||
        s.EndsWith("_gamestats.csv", StringComparison.OrdinalIgnoreCase) ||
        s.EndsWith("latest_export.json", StringComparison.OrdinalIgnoreCase)))
        Fail("Found the old comparison writer");
    if (!strings.Contains("_stats.json") || !strings.Contains("_playbyplay.csv"))
        Fail("Missing official stats file name");
    foreach (var s in new[]{"shift","teamtravel","goalieTimeOnIce","distanceSkated","goalieDistanceSkated",
                             "feeds1|zones1|spans1|goals1","goalie=","|a1=","|a2="})
        if(!strings.Contains(s)) Fail("Missing export field " + s);
    var image = dll.Resources.OfType<EmbeddedResource>().SingleOrDefault(r => r.Name == "StatsTooltip.PHLShield.png");
    if (image == null || !File.ReadAllBytes(args[1]).SequenceEqual(image.GetResourceData()))
        Fail("Missing or changed embedded shield");

    int types = 0, members = 0, patches = 0, bindings = 0;
    foreach (var type in dll.GetTypeReferences().Where(t => files.Contains(t.Scope.Name))) {
        if (type.Resolve() == null) Fail("Type " + type);
        ++types;
    }
    foreach (var m in dll.GetMemberReferences().Where(m => files.Contains(m.DeclaringType.Scope.Name))) {
        if (m.Resolve() == null) Fail("Member " + m);
        ++members;
    }
    foreach (var type in dll.GetTypes()) {
        foreach (var attr in type.CustomAttributes.Where(a => a.AttributeType.FullName == "HarmonyLib.HarmonyPatch")) {
            var spec = attr.ConstructorArguments;
            var target = ((TypeReference)spec[0].Value).Resolve();
            string name = (string)spec[1].Value;
            var matches = target.Methods.Where(m => m.Name == name);
            if (spec.Count == 3 && spec[2].Value is CustomAttributeArgument[] signature) {
                var paramTypes = signature.Select(a => ((TypeReference)a.Value).FullName).ToArray();
                matches = matches.Where(m => paramTypes.SequenceEqual(m.Parameters.Select(p => p.ParameterType.FullName)));
            } else if (spec.Count != 2) {
                Fail("Unsupported Harmony signature " + type.Name);
                continue;
            }
            ++patches;
            if (matches.Count() != 1) {
                Fail($"Expected one target for {target.Name}.{name}, got {matches.Count()}");
                continue;
            }
            var original = matches.Single();
            var callbacks = type.Methods.Where(m => m.Name is "Prefix" or "Postfix").ToArray();
            if (callbacks.Length == 0 || callbacks.Any(m => !m.IsStatic)) Fail("Invalid callback " + type.Name);
            foreach (var callback in callbacks) {
                if (name == "RecordPassAttempted") {
                    // Debug can put a sequence-point nop before the protected region.
                    var code = callback.Body.Instructions;
                    var first = code.First(i => i.OpCode.Code != Mono.Cecil.Cil.Code.Nop);
                    var attempt = code.FirstOrDefault(i => i.Operand is MethodReference m && m.Name == "MarkAttempt");
                    if (attempt == null || !callback.Body.ExceptionHandlers.Any(h =>
                        h.CatchType?.FullName == "System.Exception" && h.TryStart.Offset <= first.Offset &&
                        attempt.Offset < h.TryEnd.Offset))
                        Fail("Pass tracking must guard the postfix through MarkAttempt");
                }
                foreach (var arg in callback.Parameters) {
                    ++bindings;
                    string key = arg.Name;
                    TypeReference actual;
                    if (key == "__result") actual = original.ReturnType;
                    else if (key == "__instance" && !original.IsStatic) actual = target;
                    else if (key.StartsWith("__") && int.TryParse(key.Substring(2), out int i))
                        actual = original.Parameters.ElementAtOrDefault(i)?.ParameterType;
                    else actual = original.Parameters.SingleOrDefault(p => p.Name == key)?.ParameterType;
                    string expected = arg.ParameterType.FullName.TrimEnd('&');
                    if (actual?.FullName.TrimEnd('&') != expected)
                        Fail($"{target.Name}.{name} {key} needs {expected}, got {actual?.FullName ?? "missing"}");
                }
            }
        }
    }
    if (patches == 0) Fail("No Harmony hooks found");
    var board = dll.GetTypeReferences().Single(t => t.Name == "UIScoreboard").Resolve();
    foreach (string field in new[] { "playerRows", "scoreboard" })
        if (!board.Fields.Any(f => f.Name == field && !f.IsStatic)) Fail("UIScoreboard." + field);
    var manager=dll.GetTypeReferences().Single(t=>t.Name=="GameModeManager").Resolve();
    var standard=manager.Module.GetTypes().SingleOrDefault(t=>t.Name.StartsWith("StandardGameMode"+(char)96));
    if (manager==null || !manager.Fields.Any(f=>f.Name=="selectedGameMode" && !f.IsStatic))
        Fail("GameModeManager.selectedGameMode");
    if (standard==null || !standard.Fields.Any(f=>f.Name=="gameResult" && f.FieldType.Name=="GameResult" &&
        !f.IsStatic && f.IsFamily)) Fail("StandardGameMode.gameResult");
    Console.WriteLine($"{label}  {references.Length} libraries, {types} types, {members} members, {patches} Harmony targets, {bindings} bound arguments, 2 UI fields, 2 result fields");
}
foreach (string issue in problems) Console.Error.WriteLine(issue);
if (problems.Count == 0) Console.WriteLine("PASS  References, patch signatures, release assets and export pair");
return problems.Count == 0 ? 0 : 1;
