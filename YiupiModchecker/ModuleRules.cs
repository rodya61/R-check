using System;
using System.Collections.Generic;
using System.Linq;

namespace YiupiModchecker;

internal static class ModuleRules
{
	public const string Prefix = "Модуль: ";

	// Match a complete class name, never a substring of a setting or translation.
	// The dictionary is only a prefilter: inspect the actual JVM declaration below.
	private static readonly Dictionary<string, string> Classes = BuildClasses();

	private static Dictionary<string, string> BuildClasses()
	{
		string[] names =
		[
			"AntiBot", "AimBot", "ProjectileAimBot", "AimAssist", "AttackAura", "KillAura", "CrystalAura",
			"HitBoxes", "Criticals", "TriggerBot", "AutoClicker", "TapeMouse", "TapeMause", "AutoTotem",
			"AutoPot", "AutoPotion", "AutoSwap", "AutoCrystal", "AutoArmor", "Velocity", "Reach",
			"Speed", "NoWeb", "NoSlow", "NoSlowDown", "NoMove", "Spider", "AirStuck", "NoFall",
			"Flight", "Fly", "LongJump", "HighJump", "Strafe", "BHop", "NoClip", "Scaffold", "NoPush",
			"InventoryMove", "ChestStealer", "ItemScroller", "FreeCam", "FreeCamera", "XRay",
			"PlayerESP", "EntityESP", "BlockESP", "ShaderESP", "TargetESP", "ItemESP", "StorageESP",
			"Tracers", "WallHack", "BackTrack", "Timer", "FastUse", "FastBreak", "FastPlace",
			"ClickHelper", "AutoTool", "ElytraHelper", "NoSlotChange", "NoFriendDamage", "NoDelay",
			"PotionFarmer", "FastBow", "AutoSprint", "AutoFarm", "ChestAura", "NoRender"
		];
		var classes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		foreach (string name in names)
		{
			classes.Add(name + ".class", name);
			classes.Add(name + "Module.class", name);
		}
		foreach (string suffix in new[] { "Mod", "Client", "Handler", "Controller" })
			classes.Add("AutoClicker" + suffix + ".class", "AutoClicker");
		return classes;
	}

	public static bool IsCandidate(string name) => Classes.ContainsKey(name);
	public static bool IsModule(string hint) => hint.StartsWith(Prefix, StringComparison.Ordinal);
	public static string ClassName(string hint)
	{
		int separator = hint.IndexOf(" · ", StringComparison.Ordinal);
		return hint[Prefix.Length..(separator < 0 ? hint.Length : separator)];
	}
	public static bool IsCheatModule(string hint) => IsModule(hint) &&
		hint[Prefix.Length..] is not ("FreeCam" or "FreeCamera" or "ItemScroller" or "TapeMouse" or "TapeMause");

	public static void Collect(string fileName, ReadOnlySpan<byte> bytes, HashSet<string> hits)
	{
		bool candidate = Classes.TryGetValue(fileName, out string name);
		bool bindings = hits.Contains("AutoTotem") && IsBindingTable(bytes);
		if (!candidate && !bindings && !hits.Contains("NoMove") && !hits.Contains("AutoSwitch")) return;
		var cf = ClassFileParser.Parse(bytes.ToArray());
		if (cf == null) return;

		// Avoid noMoveFishingRodLine, noMovePasses and autoSwitchBack, while keeping
		// standalone identifiers, class references and names ending in Module.
		foreach (string word in WeakWords)
			if (hits.Contains(word) && !cf.CP.OfType<CpUtf8>().Any(s => IsIdentifier(s.Value, word)))
				hits.Remove(word);

		if (bindings && cf.Methods.Any(m => m.Name == "initDefaults") &&
			!cf.CP.OfType<CpUtf8>().Any(s => s.Value.Contains("AutoTotem", StringComparison.OrdinalIgnoreCase)
				&& !s.Value.Equals("AutoTotem", StringComparison.OrdinalIgnoreCase)))
			hits.Remove("AutoTotem");

		if (!candidate || !fileName.Equals(ClassFile.ShortClass(cf.ThisName) + ".class", StringComparison.OrdinalIgnoreCase))
			return;
		bool module = ClassFile.ShortClass(cf.SuperName) is "Module" or "ModuleBase" or "BaseModule" or "ToggleModule" or "ToggleableModule"
			|| cf.CP.OfType<CpUtf8>().Any(s => s.Value.EndsWith("/ModuleInfo;", StringComparison.Ordinal) ||
				s.Value.EndsWith("/ModuleRegister;", StringComparison.Ordinal));
		// Standalone Fabric/Forge clickers need not inherit a client module base.
		if ((!module && name != "AutoClicker") || !cf.Methods.Any(m => m.Code != null && !m.Name.StartsWith('<'))) return;

		// Descriptions in a translation bundle are not module declarations.
		// Add aliases only when the implementation itself provides the evidence.
		if (name == "ClickHelper")
		{
			if (!cf.CP.OfType<CpUtf8>().Any(s => s.Value.Contains("автокликер", StringComparison.OrdinalIgnoreCase)) ||
				!HasMethod("onKey") || !HasMethod("findSlotAndStart")) return;
			name += " · AutoClicker";
		}
		if (name == "EntityESP" && cf.Fields.Any(f => f.Name == "player") && HasMethod("drawBox") && HasMethod("renderBox"))
			name += " · Player ESP";
		hits.Add(Prefix + name);

		bool HasMethod(string method) => cf.Methods.Any(m => m.Name == method && m.Code != null);
	}

	private static readonly string[] WeakWords = ["NoMove", "AutoSwitch"];

	private static bool IsIdentifier(string value, string word)
	{
		var token = value.AsSpan().TrimEnd(';');
		token = token[(token.LastIndexOfAny('/', '.', '$') + 1)..];
		return token.Equals(word, StringComparison.OrdinalIgnoreCase)
			|| token.Equals(word + "Module", StringComparison.OrdinalIgnoreCase);
	}

	public static bool IsBindingTable(ReadOnlySpan<byte> bytes) =>
		bytes.IndexOf("initDefaults"u8) >= 0 && bytes.IndexOf("BINDINGS"u8) >= 0 && bytes.IndexOf("auto_stun"u8) >= 0;

	public static void RemoveDuplicateStrings(HashSet<string> hits)
	{
		if (hits.Count < 2) return;
		foreach (string hint in hits.Where(IsModule).ToArray())
		{
			string name = ClassName(hint);
			hits.Remove(name);
			if (name == "FreeCamera") hits.Remove("FreeCam");
			if (name == "AutoPotion") hits.Remove("AutoPot");
		}
		if (hits.Contains("Макрос: AutoShieldBreaker")) hits.Remove("ShieldBreaker");
		if (hits.Contains("Макрос: AutoAnchor")) hits.Remove("AutoAnchor");
	}
}
