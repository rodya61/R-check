using System;
using System.Collections.Generic;
using System.Linq;

namespace YiupiModchecker;

// Match the implementation in one JVM class. The shared keybind menu lists
// modules that may not actually be installed, so its strings aren't evidence.
internal static class MacroRules
{
	private sealed record Controller(string ClassName, string Label, string Action, string Step, string Support);
	internal readonly record struct Match(string Label, string Highlight);

	private static readonly Controller[] Controllers =
	[
		new("ShieldAxeController", "AutoShieldBreaker", "handleSwappedToAxe", "executeStrike", "isTargetShielding"),
		new("SunderController", "AutoStunSlime", "executeAutoStrikeMace", "executeAutoStrikeAxe", "detectAndTrigger"),
		new("AnchorController", "AutoAnchor", "performDetonate", "performCharge", "findGlowstoneSlot"),
		new("SpearSwapController", "AutoSpear", "executeSpearAction", "findSpearSlot", "restoreSlot"),
		new("VirionArcController", "AutoCart", "beginPlacementSequence", "findTntMinecartSlot", "trackBowRelease"),
		new("RedstoneTickEngine", "AutoMace", "performMaceSwap", "findBestMaceSlot", "onAttackEntity"),
		new("CartRefillController", "CartRefill", "scheduleRefill", "detectSpentCart", "findInventoryCart"),
		new("WaterDropController", "AutoWaterDrop", "executeDrop", "findDropItemInHotbar", "processWaitingPickup")
	];

	// Class names only select candidates for early inspection before the database
	// shortcut. Unknown JARs also get the same code checks under arbitrary names.
	private static readonly HashSet<string> Candidates = Controllers.Select(c => c.ClassName + ".class")
		.Append("PandaLipsCycle.class").Append("PandaLipsListing.class").ToHashSet(StringComparer.OrdinalIgnoreCase);
	public static bool IsCandidate(string name) => Candidates.Contains(name);

	private const string Search = "com/terraformersmc/modmenu/util/mod/ModSearch;search";
	private static readonly HashSet<string> Probes = Controllers.Select(c => c.Action)
		.Append("lunge_3").Append(Search).ToHashSet(StringComparer.Ordinal);
	public static IEnumerable<string> Prefilter => Probes;
	public static bool IsRule(string hint) => hint.StartsWith("Макрос: ", StringComparison.Ordinal) || hint == Hidden;
	private const string Hidden = "Скрытие в Mod Menu";

	// Probes run in the existing single-pass matcher, but never become findings
	// on their own. Only parse candidate classes, using exactly the bytes read.
	public static List<Match>? Resolve(ReadOnlySpan<byte> bytes, HashSet<string> hits)
	{
		if (hits.Count == 0 || hits.RemoveWhere(Probes.Contains) == 0) return null;
		var cf = ClassFileParser.Parse(bytes.ToArray());
		if (cf == null) return null;
		var methods = cf.Methods.Where(m => m.Code != null).Select(m => m.Name).ToHashSet(StringComparer.Ordinal);
		var matches = new List<Match>();
		foreach (var rule in Controllers)
			if (methods.Contains(rule.Action) && methods.Contains(rule.Step) && methods.Contains(rule.Support))
				matches.Add(new("Макрос: " + rule.Label, rule.Action));

		// PandaLips uses short internal names. Check the Minecraft method references
		// for both official and intermediary mappings, plus its item selection data.
		if (Literal("lunge_3") && Literal("form_id:3") && Literal("_spear"))
		{
			if (Ref("net/minecraft/client/Minecraft", "startAttack", "()Z") &&
				Ref("net/minecraft/world/entity/player/Inventory", "setSelectedSlot", "(I)V") &&
				Ref("net/minecraft/client/multiplayer/MultiPlayerGameMode", "ensureHasSentCarriedItem", "()V"))
				matches.Add(new("Макрос: PandaLips", "startAttack"));
			else if (Ref("net/minecraft/class_310", "method_1536", "()Z") &&
				Ref("net/minecraft/class_1661", "method_61496", "(I)V") &&
				Ref("net/minecraft/class_636", "method_2911", "()V"))
				matches.Add(new("Макрос: PandaLips", "method_1536"));
		}

		if (methods.Contains("visible") && Literal("pandalips") &&
			Ref("com/terraformersmc/modmenu/util/mod/Mod", "getId", "()Ljava/lang/String;") &&
			cf.CP.OfType<CpUtf8>().Any(s => s.Value.Contains(Search, StringComparison.Ordinal)) &&
			cf.CP.OfType<CpUtf8>().Any(s => s.Value == "Lorg/spongepowered/asm/mixin/injection/ModifyArg;"))
			matches.Add(new(Hidden, "getId"));
		return matches;

		bool Literal(string value) => cf.CP.OfType<CpString>().Any(s => cf.Utf8(s.StrIdx) == value);
		bool Ref(string owner, string name, string descriptor) => cf.CP.OfType<CpRef>().Any(r =>
			cf.ClassName(r.ClassIdx) == owner && r.NatIdx < cf.CP.Length && cf.CP[r.NatIdx] is CpNameAndType nat &&
			cf.Utf8(nat.NameIdx) == name && cf.Utf8(nat.DescIdx) == descriptor);
	}
}
