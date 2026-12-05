using CommandBrowser;
using Mono.Cecil;
using Mono.Cecil.Cil;

static void Check(bool condition, string reason)
{
    if (!condition) throw new Exception(reason);
}

var text = Filter.Normalize("<style=cIsDamage>Óculos</style> CritGlasses Critical strike chance");
Check(Filter.Matches(text, Filter.Words("oculos CRIT"), Category.Critical | Category.Damage, Category.Critical | Category.Healing, false), "Search/ANY failed");
Check(!Filter.Matches(text, Filter.Words("oculos"), Category.Critical | Category.Damage, Category.Critical | Category.Healing, true), "ALL accepted missing category");
Check(Filter.Matches(text, Filter.Words(""), Category.None, Category.None, true), "Reset/unknown fallback not visible");
Check(!Filter.Matches(text, Filter.Words("nonexistent"), Category.Critical, Category.None, false), "Zero-match query failed");
Console.WriteLine("PASS: search normalization, ANY/ALL, reset and empty results.");
var bleed = Effects.For("BleedOnHit", "Chance to bleed on hit.");
var collapse = Effects.For("BleedOnHitVoid", "Collapse enemies. Corrupts all Tri-Tip Daggers.");
Check(SearchQuery.Parse("has:bleed has:damage -has:burn").Matches("tri-tip dagger", Category.Damage, bleed), "Combined has clauses failed");
Check(!SearchQuery.Parse("has:bleed").Matches("needletick BleedOnHitVoid", Category.Damage, collapse), "Bleed substring incorrectly matched collapse item");
Check(SearchQuery.Parse("has:sangramento").Matches("dagger", Category.Damage, bleed), "Effect alias failed");
Check(!SearchQuery.Parse("-has:bleed").Matches("dagger", Category.Damage, bleed), "Excluded effect still matched");
Check(SearchQuery.Parse("has:\"attack speed\"").Matches("syringe", Category.AttackSpeed, new()), "Quoted category phrase failed");
Check(SearchQuery.Parse("has:bleed,burn").Matches("dagger", Category.Damage, bleed), "Effect OR alternatives failed");
Check(!SearchQuery.Parse("has:").Matches("dagger", Category.Damage, bleed) && SearchQuery.Parse("has:").Error != null, "Incomplete has query must give an error");
Check(SearchQuery.Parse("\"unclosed").Error != null, "Unclosed quote not detected");
Check(Effects.For("TestModItem", "Applies bleeding.").Contains("bleed"), "Modded description fallback failed");
Check(SearchQuery.Parse("has:crit").Matches("modded relic", Category.Damage, Effects.For("ModdedCritRelic", "Increases critical strike chance.")), "Modded narrow category inference failed");
Effects.Register("TestModItem", "poison");
Check(!Effects.For("TestModItem", "Applies bleeding.").Contains("bleed"), "Explicit effect rules must override inference");
var names = new[] { new CompletionName { Name = "Soldier's Syringe", InternalName = "Syringe" }, new CompletionName { Name = "Soldier's Syringe", InternalName = "Duplicate" } };
string partial = "has:attackspeed syr -has:burn";
var choices = CompletionEngine.Suggest(partial, 19, names);
Check(choices.Count == 1 && choices[0].Label == "Soldier's Syringe", "Completion must use offered names and deduplicate labels");
string completed = CompletionEngine.Apply(partial, choices[0]);
Check(completed == "has:attackspeed \"Soldier's Syringe\" -has:burn", "Completion lost other query clauses");
Check(SearchQuery.Parse(completed).Matches("soldier's syringe", Category.AttackSpeed, new()), "Completed name must be a valid search phrase");
var effectChoices = CompletionEngine.Suggest("-has:ble", 8, names);
Check(effectChoices.Count > 0 && CompletionEngine.Apply("-has:ble", effectChoices[0]) == "-has:bleed", "Effect completion failed");
Check(CompletionEngine.Suggest("has:attack-", 11, names).Exists(x => x.Replacement == "has:attackspeed"), "Hyphenated partial alias completion failed");
Check(CompletionEngine.Suggest("unrelated", 9, names).Count == 0, "Completion must not fabricate catalog names");
Console.WriteLine("PASS: has queries/negation/aliases/OR, exact collapse exclusion, modded fallback/override and name/effect completion preserving other clauses.");
var predatory = Effects.For("AttackSpeedOnCritRare", "Gain critical chance. Critical strikes increase <style=cIsDamage>attack speed</style> for 3s.", "AttackSpeedOnCrit");
Category predatoryCategories = Effects.ResolveCategories(Category.Damage, predatory);
Check(Filter.Matches("predatory instincts", Array.Empty<string>(), predatoryCategories, Category.AttackSpeed, false), "Attack Speed button lost Predatory Instincts quality metadata");
Check(SearchQuery.Parse("has:attackspeed").Matches("predatory instincts", predatoryCategories, predatory), "Attack Speed query and category button disagree");
Check(Effects.ResolveCategories(Category.None, predatory, true) == Category.None && !SearchQuery.Parse("has:crit").Matches("predatory instincts", Category.None, predatory, true), "Explicit category override was overwritten by inference");
Check(Effects.For("BleedOnHitVoidRare", "Collapse enemies.", "BleedOnHitVoid").Contains("collapse") && !Effects.For("BleedOnHitVoidRare", "Collapse enemies.", "BleedOnHitVoid").Contains("bleed"), "Quality effect inheritance confused collapse with bleed");
Console.WriteLine("PASS: Predatory Instincts Attack Speed button/query parity, explicit override authority and quality-base effect inheritance.");
var hoverDelay = new HoverDelayPolicy();
object firstHover = new(), secondHover = new();
Check(!hoverDelay.Allow(firstHover, 1, 0.08), "First hover must settle before native tooltip creation");
Check(!hoverDelay.Allow(firstHover, 1.04, 0.08) && hoverDelay.Allow(firstHover, 1.09, 0.08), "Repeated frame requests must not extend the same-item timer");
Check(!hoverDelay.Allow(secondHover, 1.1, 0.08), "Changing items must reset the tooltip delay");
Check(hoverDelay.Allow(secondHover, 1.11, 0), "Zero delay must preserve instant native behavior");
Check(hoverDelay.Allow(firstHover, 2, double.NaN), "Invalid delay must fail open");
hoverDelay.Reset();
Check(!hoverDelay.Allow(firstHover, 3, 0.08), "Closing/resetting must not retain a previous hover");
Console.WriteLine("PASS: stable-hover delay, target changes, zero-delay/invalid fallback and reset.");
Check(!InputPolicy.Captures(true, true, false, false), "Opening a menu alone must not capture gameplay input");
Check(InputPolicy.Captures(true, true, true, false), "Visible focused search must protect typing");
Check(InputPolicy.Captures(true, true, false, true), "Toolbar click must protect against attack passthrough");
Check(!InputPolicy.Captures(false, true, true, true), "Hidden native menu must release gameplay input");
Check(!InputPolicy.Captures(true, false, true, true), "Stale browser must release gameplay input");
Console.WriteLine("PASS: focus-only input capture; hidden/stale/native-only menus do not capture gameplay input.");
var closeGuard = new MenuCloseGuard();
Check(!closeGuard.Suppress(true, false, false, 10), "Normal native key-close behavior must remain available");
Check(closeGuard.Suppress(true, true, false, 11), "Held Alt must not close Command");
Check(closeGuard.Suppress(true, false, true, 12), "Released Alt must not close Command");
Check(closeGuard.Suppress(true, false, false, 14), "Alt release grace must cover the next two frames");
Check(!closeGuard.Suppress(true, false, false, 15), "Alt release grace must be bounded");
Check(closeGuard.Suppress(false, false, false, 20), "An unfocused game must not process native key-close");
closeGuard.FocusChanged(40);
Check(closeGuard.Suppress(true, false, false, 42), "Focus return must absorb stale Alt/Tab input");
Check(!closeGuard.Suppress(true, false, false, 43), "Focus return must restore normal behavior after grace");
Console.WriteLine("PASS: Alt/Alt-release/unfocused/focus-return close suppression and bounded grace; normal close policy preserved.");

string pluginPath = args.Length > 0 ? args[0] : "src/bin/Release/netstandard2.1/CommandBrowser.dll";
using var plugin = AssemblyDefinition.ReadAssembly(pluginPath);
IEnumerable<TypeDefinition> Types(IEnumerable<TypeDefinition> types) => types.SelectMany(t => new[] { t }.Concat(Types(t.NestedTypes)));
var methods = Types(plugin.MainModule.Types).SelectMany(t => t.Methods).Where(m => m.HasBody).ToArray();
foreach (var method in methods)
foreach (var instruction in method.Body.Instructions)
{
    if (instruction.Operand is MethodReference call)
    {
        Check(!(call.DeclaringType.FullName == "RoR2.PickupPickerController" &&
            new[] { "SubmitChoice", "SetOptionsInternal", "SetOptionsFromPickupForCommandArtifact", "HandlePickupSelected" }.Contains(call.Name)), "Plugin calls a choice/options API");
        Check(!(call.DeclaringType.FullName == "RoR2.Inventory" && (call.Name.StartsWith("Give") || call.Name.StartsWith("Remove"))), "Plugin mutates inventory");
        Check(!(call.Name is "set_timeScale" or "RemoveAllListeners" or "SetSiblingIndex"), "Plugin alters time/listeners/order");
    }
    if (instruction.OpCode == OpCodes.Stfld && instruction.Operand is FieldReference field)
        Check(!field.DeclaringType.FullName.Contains("PickupPickerController/Option"), "Plugin writes native options");
}
Console.WriteLine("PASS: compiled IL contains no choice calls, inventory changes, option writes, time-scale changes, listener removal or sibling reorder.");

if (args.Length > 1)
{
    using var game = AssemblyDefinition.ReadAssembly(args[1]);
    var gameTypes = Types(game.MainModule.Types).ToDictionary(t => t.FullName);
    bool Visible(TypeDefinition type) => type.IsNested
        ? type.IsNestedPublic && Visible(type.DeclaringType) : type.IsPublic;
    void CheckType(TypeReference reference)
    {
        if (reference is GenericInstanceType generic)
            foreach (var argument in generic.GenericArguments) CheckType(argument);
        var element = reference.GetElementType();
        if (element.FullName.StartsWith("RoR2.") && gameTypes.TryGetValue(element.FullName, out var actual))
            Check(Visible(actual), $"Non-public runtime type referenced directly: {actual.FullName}");
    }
    int checkedMembers = 0;
    foreach (var method in methods)
    {
        CheckType(method.ReturnType);
        foreach (var parameter in method.Parameters) CheckType(parameter.ParameterType);
        foreach (var variable in method.Body.Variables) CheckType(variable.VariableType);
        foreach (var instruction in method.Body.Instructions)
        {
            if (instruction.Operand is TypeReference reference) CheckType(reference);
            if (instruction.Operand is MemberReference member && member.DeclaringType != null) CheckType(member.DeclaringType);
            if (instruction.Operand is MethodReference call)
            {
                CheckType(call.ReturnType);
                foreach (var parameter in call.Parameters) CheckType(parameter.ParameterType);
            }
            if (instruction.Operand is FieldReference field) CheckType(field.FieldType);
        }
    }
    foreach (var method in methods)
    foreach (var instruction in method.Body.Instructions)
    {
        if (instruction.Operand is MethodReference call && call.DeclaringType.FullName.StartsWith("RoR2.") && gameTypes.TryGetValue(call.DeclaringType.GetElementType().FullName, out var type))
        {
            var actual = type.Methods.FirstOrDefault(m => m.Name == call.Name && m.Parameters.Count == call.Parameters.Count);
            Check(actual != null && actual.IsPublic, $"Missing/non-public runtime method: {call.FullName}");
            checkedMembers++;
        }
        if (instruction.Operand is FieldReference field && field.DeclaringType.FullName.StartsWith("RoR2.") && gameTypes.TryGetValue(field.DeclaringType.GetElementType().FullName, out type))
        {
            var actual = type.Fields.FirstOrDefault(f => f.Name == field.Name);
            Check(actual != null && actual.IsPublic, $"Missing/non-public runtime field: {field.FullName}");
            checkedMembers++;
        }
    }
    foreach (string name in new[] { "SetPickupOptions", "RemovePickupButtonAvailability" })
        Check(gameTypes["RoR2.UI.PickupPickerPanel"].Methods.Any(m => m.Name == name), $"Missing patch target {name}");
    foreach (string name in new[] { "CanSendBodyInput", "PollInputToButtonBuffers", "FixedUpdate", "Update", "SuppressAllButtonsUntilReleased" })
        Check(gameTypes["RoR2.PlayerCharacterMasterController"].Methods.Any(m => m.Name == name), $"Missing patch target {name}");
    Check(gameTypes["RoR2.UI.PickupPickerPanel"].Fields.Any(f => f.Name == "pickupOptions") &&
          gameTypes["RoR2.UI.PickupPickerPanel"].Fields.Any(f => f.Name == "buttonAllocator"), "Missing injected panel fields");
    Console.WriteLine($"PASS: {checkedMembers} direct game member references are public/present; required patch targets/panel fields exist in supplied game assembly.");
}
Console.WriteLine("No Unity runtime, detour-chain or in-game tests were executed.");
if (args.Length > 2)
{
    using var quality = AssemblyDefinition.ReadAssembly(args[2]);
    var catalog = quality.MainModule.Types.FirstOrDefault(t => t.FullName == "ItemQualities.QualityCatalog");
    var tier = quality.MainModule.Types.FirstOrDefault(t => t.FullName == "ItemQualities.QualityTier");
    Check(catalog != null && tier != null && tier.IsEnum && tier.Fields.Any(f => f.Name == "None" && f.HasConstant), "Quality base-tier metadata API is missing");
    Check(catalog.Methods.Any(m => m.IsPublic && m.IsStatic && m.Name == "GetItemIndexOfQuality" && m.ReturnType.FullName == "RoR2.ItemIndex" && m.Parameters.Count == 2 && m.Parameters[0].ParameterType.FullName == "RoR2.ItemIndex" && m.Parameters[1].ParameterType.FullName == tier.FullName), "Quality base lookup signature is missing");
    Check(!plugin.MainModule.AssemblyReferences.Any(r => r.Name == "ItemQualities"), "Optional metadata integration became a hard assembly dependency");
    Console.WriteLine("PASS: installed Quality base lookup/None enum metadata; plugin has no hard ItemQualities assembly dependency.");
}
