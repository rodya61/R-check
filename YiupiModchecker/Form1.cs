using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace YiupiModchecker;

public partial class Form1 : Form
{
	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
	private struct SHFILEINFO
	{
		public nint hIcon;

		public int iIcon;

		public uint dwAttributes;

		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
		public string szDisplayName;

		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
		public string szTypeName;
	}

	private sealed class ResultRow
	{
		public string[] Cols;

		public Color Accent;

		public Color Details;

		public string FullPath = "";

		public Findings? Matches;

		public long SizeBytes;
	}

	private sealed class ResultSection
	{
		public string Id = "";

		public string Title = "";

		public Color Color;

		public bool Collapsed;

		public int VisibleCount;

		public List<ResultRow> Rows = new List<ResultRow>();
	}

	private enum LibraryScanMode
	{
		Skip,
		BannedClassOnly,
		Full
	}

	private sealed class VerifiedCacheEntry
	{
		public string? Title { get; set; }

		public string Source { get; set; } = "";

		public long UtcTicks { get; set; }
	}

	private sealed class ModMeta
	{
		public string? Id;

		public string? Name;

		public string? Version;

		public string? Loader;

		public string? GameVersion;

		public string Display => Name ?? Id ?? "?";
	}

	private sealed class JarEntry
	{
		public long Size;

		public string Sha1 = "";
	}

	private sealed class Seg
	{
		public string Text = "";

		public Color Color;

		public bool Bold;
	}

	private static readonly HttpClient Http = new HttpClient
	{
		Timeout = TimeSpan.FromSeconds(20.0)
	};

	private const uint SHGFI_ICON = 256u;

	private const uint SHGFI_SMALLICON = 1u;

	private const uint SHGFI_USEFILEATTRIBUTES = 16u;

	private static readonly string[] DqrkisStrings = new string[21]
	{
		"dqrkis", "dqris", "Dqrkis Client", "dqrkis.xyz", "51.38.134.200", "org/chainlibs/module", "org.chainlibs.module", "lithium/fabric/compat/core/module", "auto_hit_crystal", "auto_inventory_totem",
		"auto_jump_reset", "auto_totem_hit", "shield_disabler", "walksy_optimizer", "trigger_bot", "aim_assist", "mace_swap", "hover_totem", "Search modules...", "Work With Totem",
		"Force Totem"
	};

	private static string[]? _allCheatSigs;

	private static readonly string[] StrongCheatStrings = new string[51]
	{
		"AimAssist", "AnchorTweaks", "AutoAnchor", "AutoCrystal", "AutoDoubleHand", "AutoHitCrystal", "AutoPot", "AutoTotem", "AutoArmor", "InventoryTotem",
		"JumpReset", "LegitTotem", "PingSpoof", "ShieldBreaker", "TriggerBot", "AxeSpam", "WebMacro", "FastPlace", "LiquidBounce", "GishCode",
		"Zamorozka", "WintWare", "Nursultan", "DeadCode", "Eternity", "NightMare", "Calestial", "Aristois", "DreamPool", "BleachHack",
		"TrollHack", "M3dC3t", "VenusFree", "OptimalAim", "AutoSwitch", "BetterPVP", "InvMove", "ItemSwapper", "TrajectoryPreview", "TweakerMore",
		"ClickCrystalOptimizer", "InventoryTweeks", "KillAura", "killaura", "armorhotswap", "elytra_swap", "Tweakeroo", "meteorclient", "liquidbounce/", "wurstclient",
		"impactclient"
	};

	private static readonly string[] CheatStrings = new string[79]
	{
		"AimAssist", "AnchorTweaks", "AutoAnchor", "AutoCrystal", "AutoDoubleHand", "AutoHitCrystal", "AutoPot", "AutoTotem", "AutoArmor", "InventoryTotem",
		"JumpReset", "LegitTotem", "PingSpoof", "SelfDestruct", "ShieldBreaker", "TriggerBot", "AxeSpam", "WebMacro", "FastPlace", "LiquidBounce",
		"Wurst", "GishCode", "Inertia", "Impact", "Zamorozka", "WintWare", "Nursultan", "Akrien", "Sigma", "DeadCode",
		"Eternity", "Wexside", "Matix", "Celestial", "ArchWare", "NightMare", "Fluger", "Fatal", "Expensive", "Minced",
		"Meteor", "Calestial", "Nova", "Aristois", "DreamPool", "Excellent", "Bleach", "BleachHack", "TrollHack", "Cascade",
		"Catalyst", "M3dC3t", "VenusFree", "Lumberjack", "OptimalAim", "AutoSwitch", "BetterPVP", "InvMove", "ItemSwapper", "TrajectoryPreview",
		"TweakerMore", "ClickCrystalOptimizer", "InventoryTweeks", "KillAura", "killaura", "cheat", "verist", "SpeedWalk", "hitbox", "armorhotswap",
		"elytra_swap", "baritone", "Bariton", "undetectable", "Tweakeroo", "Thunder", "Prestige", "Boze", "Cosmos"
	};

	private static readonly string[] CheatNames = new string[68]
	{
		"liquidbounce", "wurst", "gishcode", "impact", "zamorozka", "wintware", "nursultan", "akrien", "sigma", "deadcode",
		"eternity", "wexside", "matix", "celestial", "archware", "nightmare", "fluger", "fatal", "expensive", "minced",
		"meteor", "calestial", "nova", "aristois", "dreampool", "excellent", "bleach", "bleachhack", "armorhotswap", "elytra-swap",
		"elytra_swap", "skill", "tweakeroo", "thunder", "prestige", "boze", "cosmos", "trollhack", "cascade", "m3dc3t",
		"flauncher", "venusfree", "lumberjack", "bariton", "baritone", "optimaluim", "autoswitch", "betterpvp", "invmove", "itemswapper",
		"trajectorypreview", "tweakermore", "clickcrystaloptimizer", "inventorytweeks", "killaura", "cheat", "verist", "combatnouveau", "motorassistancemod", "motorassistance",
		"speedwalk", "dreamhack", "sigma-client", "rise", "delta", "rich", "ghast", "cortex"
	};

	private static readonly string[] CheatClassPaths = new string[31]
	{
		"liquidbounce/", "meteorclient/", "wurst/", "impact/", "zamorozka/", "wintware/", "nursultan/", "akrien/", "sigma/", "deadcode/",
		"eternity/", "wexside/", "archware/", "nightmare/", "fluger/", "aristois/", "dreampool/", "bleachhack/", "trollhack/", "cascade/",
		"venusfree/", "venus/client", "flauncher/", "lumberjack/", "tweakeroo/", "baritone/", "optimaluim/", "invmove/", "itemswapper/", "trajectorypreview/",
		"tweakermore/"
	};

	private static readonly string[] BannedStrings = new string[22]
	{
		"ViaBack", "MouseTweaks", "ItemScroller", "BetterHitReg", "TTMouse", "TapeMouse", "PulseVisual", "FreeCam", "ConsumableOptimizer", "DelayOptimizer",
		"PvpOptimizer", "PVPOptimizer", "NoDelayMod", "PingEqualizer", "GoldenAppleCounter", "GappleCounter", "HotbarPriorityChanger", "ItemPriority", "HotbarScroller", "AutoScroll",
		"BetterHitReg+", "BetterHitregPlus"
	};

	private static readonly string[] ExtraCheatStrings = new string[7] { "FreezeModule", "PlayerFreeze", "FreezePlayer", "FreezeMechanic", "AntiMove", "NoMove", "StopMovement" };

	private static readonly string[] BannedClassPaths = new string[36]
	{
		"net/xolt/freecam", "me/srrapero720/wifreecam", "wi_freecam", "wifreecam", "com/mcpvp", "com/jasspir/betterhitreg", "betterhitreg/", "consumable_optimizer", "consumableoptimizer/", "delayoptimizer/",
		"pvpoptimizer/", "pvp_optimizer", "com/bobshotbaroptimizer", "bobshotbaroptimizer/", "com/jello/pvpoptimizer", "jello/pvpoptimizer", "ravineclaw/pingequalizer", "pingequalizer/", "ping_equalizer", "goldapplecounter/",
		"cobweb/counter", "cobwebcounter", "hotbarpriority/", "prioritymod/", "hotbarprioritychanger/", "fi/dy/masa/itemscroller", "ru/vidtu/hcscr", "com/vidtu/hcscr", "com/kennybc/multibinds", "net/kennybc/multibinds",
		"multikeybindings/", "multi_key_bindings/", "potioncounter/", "potion_counter/", "net/uku/potioncounter", "com/uku/potioncounter"
	};

	private static readonly string[] BannedNames = new string[55]
	{
		"mousetweaks", "itemscroller", "betterhitreg", "ttmouse", "tapemouse", "pulsevisual", "freecam", "consumableoptimizer", "consumable-optimizer", "delayoptimizer",
		"delay-optimizer", "no-delay", "nodelay", "no-delay-mod", "pvp-optimizer", "pvpoptimizer", "pvp-optmizer", "pvpoptmizer", "jello-pvp-optimizer", "jello_pvp_optimizer",
		"bobs-hotbar-optimizer", "bobshotbaroptimizer", "pingequalizer", "ping-equalizer", "ravenclaws-ping-equalizer", "gold-apple-counter", "goldapplecounter", "gapple-counter", "gapplecounter", "priority",
		"hotbarprioritychanger", "hotbar-priority", "betterhitreg+", "better-hitreg", "better_hitreg", "mcpvp", "mcpvp-mod", "healthindicator", "health-indicator", "healthindicators",
		"health-indicators", "hpindicator", "hp-indicator", "playerhealth", "player-health", "hcscr", "multi-key-bindings", "multikeybindings", "multi_key_bindings", "potioncounter",
		"potion-counter", "potion_counter", "viaback", "viafabricplus", "viafabric"
	};

	private static readonly string[] SkipDirs = new string[38]
	{
		"\\java\\", "\\jdk\\", "\\jre\\", "\\gradle\\", "\\maven\\", "\\android\\", "\\intellij\\", "\\idea\\", "\\eclipse\\", "\\windows\\",
		"\\system32\\", "\\.gradle\\", "\\.m2\\", "\\libraries\\", "\\library\\", "\\libs\\", "\\lib\\", "\\versions\\", "\\runtime\\", "\\natives\\",
		"\\assets\\", "\\cache\\", "\\temp\\", "\\tmp\\", "\\config\\", "\\configs\\", "\\shaderpacks\\", "\\resourcepacks\\", "\\texturepacks\\", "\\screenshots\\",
		"\\logs\\", "\\crash-reports\\", "\\backups\\", "\\saves\\", "\\schematics\\", "\\data\\", "\\datapacks\\", "\\dependencies\\"
	};

	private static readonly string[] RemapCacheDirs = new string[5] { "\\processedmods\\", "\\processmods\\", "\\.connector\\", "\\remappedjars\\", "\\.fabric\\" };

	private static readonly string[] LauncherMarkers = new string[18]
	{
		"\\.minecraft\\", "\\minecraft\\mods\\", "\\minecraft\\resourcepacks\\", "\\tlauncher\\", "\\feather\\", "\\lunarclient\\", "\\prismlauncher\\", "\\curseforge\\", "\\modrinthapp\\", "\\modrinth app\\",
		"\\atlauncher\\", "\\multimc\\", "\\polymc\\", "\\gdlauncher\\", "\\sklauncher\\", "\\ogulniega\\", "\\badlion\\", "\\cheatbreaker\\"
	};

	private static readonly Dictionary<string, (long Min, long Max)> _librarySizeRanges = new Dictionary<string, (long, long)>(StringComparer.OrdinalIgnoreCase)
	{
		{
			"authlib",
			(50000L, 300000L)
		},
		{
			"brigadier",
			(40000L, 200000L)
		},
		{
			"datafixerupper",
			(400000L, 1500000L)
		},
		{
			"logging",
			(10000L, 100000L)
		},
		{
			"patchy",
			(1000L, 20000L)
		},
		{
			"blocklist",
			(500L, 10000L)
		},
		{
			"text2speech",
			(5000L, 60000L)
		},
		{
			"jtracy",
			(5000L, 60000L)
		},
		{
			"netty-buffer",
			(200000L, 600000L)
		},
		{
			"netty-codec-base",
			(80000L, 400000L)
		},
		{
			"netty-codec-http",
			(300000L, 1000000L)
		},
		{
			"netty-codec-compression",
			(80000L, 400000L)
		},
		{
			"netty-common",
			(400000L, 1200000L)
		},
		{
			"netty-handler",
			(300000L, 900000L)
		},
		{
			"netty-resolver",
			(20000L, 150000L)
		},
		{
			"netty-transport",
			(200000L, 800000L)
		},
		{
			"lwjgl",
			(800000L, 2000000L)
		},
		{
			"lwjgl-glfw",
			(80000L, 400000L)
		},
		{
			"lwjgl-opengl",
			(500000L, 1500000L)
		},
		{
			"lwjgl-openal",
			(80000L, 400000L)
		},
		{
			"lwjgl-stb",
			(80000L, 400000L)
		},
		{
			"lwjgl-freetype",
			(200000L, 800000L)
		},
		{
			"lwjgl-jemalloc",
			(20000L, 150000L)
		},
		{
			"lwjgl-tinyfd",
			(8000L, 60000L)
		},
		{
			"fastutil",
			(15000000L, 35000000L)
		},
		{
			"icu4j",
			(8000000L, 20000000L)
		},
		{
			"guava",
			(1500000L, 5000000L)
		},
		{
			"log4j-core",
			(800000L, 3000000L)
		},
		{
			"log4j-api",
			(100000L, 600000L)
		},
		{
			"gson",
			(100000L, 500000L)
		},
		{
			"commons-compress",
			(400000L, 2000000L)
		},
		{
			"commons-lang3",
			(300000L, 1200000L)
		},
		{
			"commons-codec",
			(200000L, 600000L)
		},
		{
			"commons-io",
			(200000L, 900000L)
		},
		{
			"jna",
			(1000000L, 4000000L)
		},
		{
			"jna-platform",
			(800000L, 2500000L)
		},
		{
			"joml",
			(400000L, 1500000L)
		},
		{
			"jopt-simple",
			(40000L, 200000L)
		},
		{
			"slf4j-api",
			(20000L, 150000L)
		},
		{
			"lz4-java",
			(400000L, 1500000L)
		},
		{
			"oshi-core",
			(500000L, 2000000L)
		},
		{
			"msal4j",
			(200000L, 800000L)
		},
		{
			"azure-json",
			(100000L, 600000L)
		},
		{
			"jspecify",
			(1000L, 15000L)
		},
		{
			"jorbis",
			(50000L, 200000L)
		},
		{
			"failureaccess",
			(5000L, 30000L)
		}
	};

	private static readonly HashSet<string> _libraryWhitelist = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
	{
		"fabric-loader", "net_fabricmc_fabric_loader", "fabricloader", "fabric-api", "fabric_api", "lockout-fabric", "lockout_fabric", "netty-codec", "netty-transport", "netty-handler",
		"netty-buffer", "netty-common", "netty-resolver", "netty-codec-http", "netty-codec-compression", "netty-transport-classes-epoll", "netty-transport-native-unix", "log4j-core", "log4j-api", "log4j",
		"h2", "h2-", "postgresql", "sqlite-jdbc", "fabric-loader-0", "net-fabricmc"
	};

	private static readonly long _unknownLibMaxSize = _librarySizeRanges.Values.Max(((long Min, long Max) r) => r.Max) + 5000000;

	private static readonly string[] _controlledNamespaces = new string[8] { "com\\mojang\\", "net\\minecraft\\", "net\\minecraftforge\\", "net\\neoforged\\", "net\\fabricmc\\", "org\\quiltmc\\", "org\\lwjgl\\", "io\\netty\\" };

	private RichTextBox _out;

	private FlatBtn _btnScan;

	private FlatBtn _btnPC;

	private FlatBtn _btnBrowse;

	private FlatBtn _btnClear;

	private RoundInput _pathBox;

	private GlowProgress _pb;

	private Label _pbLbl;

	private Label _lV;

	private Label _lU;

	private Label _lC;

	private Label _lB;



	private DarkListView _resultsLv;

	private static readonly Font LvColHdrFont = new Font("Segoe UI", 8.5f, FontStyle.Bold);

	private static readonly Font LvSecHdrFont = new Font("Segoe UI", 10.5f, FontStyle.Bold);

	private readonly List<(int S, int E, string F)> _links = new List<(int, int, string)>();

	private readonly List<ResultSection> _resultSections = new List<ResultSection>();

	private bool _sizingColumns;

	private Label? _bcvStatus;

	private Label? _emptyHint;

	private HashSet<string> _loadedJars = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

	private readonly ConcurrentDictionary<string, byte> _dbFailed = new ConcurrentDictionary<string, byte>(StringComparer.OrdinalIgnoreCase);

	private bool _onlyLoadedMods;

	private Action? _showBcvAction;

	private Action? _showCompareAction;

	private Action<string>? _openJarInBcv;

	private string? _pendingBcvFile;

	private static readonly string[] SkipFilePaths = Array.Empty<string>();

	private static readonly string CachePath = Path.Combine(AppDataDir(), "verified-cache.json");

	private static readonly object CacheLock = new object();

	private static Dictionary<string, VerifiedCacheEntry> VerifiedCache = new Dictionary<string, VerifiedCacheEntry>(StringComparer.OrdinalIgnoreCase);

	private const int MaxApiRetries = 3;

	private static readonly TimeSpan MissTtl = TimeSpan.FromDays(7.0);

	private static readonly TimeSpan HitTtl = TimeSpan.FromDays(90.0);

	private static readonly string[] NeverReportHits = new string[9] { "Inertia", "SelfDestruct", "undetectable", "undetect", "Undetectable", "catalyst", "catalyst/", "Catalyst", "sculk_catalyst" };

	private static readonly string[] JumpResetLegitMarkers = new string[10] { "feather.modulename.jumpreset", "feather.moduledescription.jumpreset", "qq.JUMP_RESET", "gg/dawn/feather", "gg.dawn.feather", "net/digitalingot/", "net.digitalingot.", "digitalingot.vendor", "feather.modulename", "feather.modules" };

	private int _sortCol = -1;

	private bool _sortAsc = true;

	private static readonly byte[][] DoomsdayPatterns = new byte[3][]
	{
		Convert.FromHexString("6161370E160609949E0029033EA7000A2C1D03548403011D1008A1FFF6033EA7000A2B1D03548403011D07A1FFF710FEAC150599001A2A160C14005C6588B800"),
		Convert.FromHexString("0C1504851D85160A6161370E160609949E0029033EA7000A2C1D03548403011D1008A1FFF6033EA7000A2B1D03548403011D07A1FFF710FEAC150599001A2A16"),
		Convert.FromHexString("5910071088544C2A2BB8004D3B033DA7000A2B1C03548402011C1008A1FFF61A9E000C1A110800A2000503AC04AC00000000000A0005004E000101FA000001D3")
	};

	private static readonly string[] DoomsdayClassNames = new string[11]
	{
		"net/java/f", "net/java/g", "net/java/h", "net/java/i", "net/java/k", "net/java/l", "net/java/m", "net/java/r", "net/java/s", "net/java/t",
		"net/java/y"
	};

	private const string ObfDummyLabel = "Doomsday";

	private static readonly string DecompilerDir = AppDataDir();

	private static readonly string FernflowerPath = Path.Combine(DecompilerDir, "fernflower.jar");

	private const string FernflowerUrl = "https://www.jetbrains.com/intellij-repository/releases/com/jetbrains/intellij/java/java-decompiler-engine/261.23567.138/java-decompiler-engine-261.23567.138.jar";

	private static readonly string FernflowerLegacyPath = Path.Combine(DecompilerDir, "fernflower-java8.jar");

	private const string FernflowerLegacyUrl = "https://www.jetbrains.com/intellij-repository/releases/com/jetbrains/intellij/java/java-decompiler-engine/201.8743.12/java-decompiler-engine-201.8743.12.jar";

	private const int LegacyFernflowerJava = 8;

	private bool _javaLinkWired;

	private const int PortableJavaMajor = 21;

	private static readonly string PortableJavaDir = Path.Combine(AppDataDir(), "jre");

	private const string PortableJavaUrl = "https://api.adoptium.net/v3/binary/latest/21/ga/windows/x64/jre/hotspot/normal/eclipse";

	private static string? _portableJavaCache;

	private bool _javaPromptShown;

	private volatile bool _javaInstalling;

	private Action<string>? _runCompare;

	private static readonly string RefCacheDir = Path.Combine(AppDataDir(), "refcache");

	private static readonly Font CmpFont = new Font("Consolas", 10f);

	private static readonly Font CmpFontBold = new Font("Consolas", 11f, FontStyle.Bold);

	private static string[] AllCheatSignatures => _allCheatSigs ?? (_allCheatSigs = BuildAllCheatSignatures());

	[DllImport("shell32.dll", CharSet = CharSet.Auto)]
	private static extern nint SHGetFileInfo(string pszPath, uint dwFileAttributes, ref SHFILEINFO psfi, uint cbFileInfo, uint uFlags);

	[DllImport("user32.dll")]
	private static extern bool DestroyIcon(nint hIcon);

	[DllImport("user32.dll")]
	private static extern bool ReleaseCapture();

	[DllImport("user32.dll")]
	private static extern nint SendMessage(nint hWnd, int msg, nint wParam, nint lParam);

	private static string[] BuildAllCheatSignatures()
	{
		HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		string[] dqrkisStrings = DqrkisStrings;
		foreach (string item in dqrkisStrings)
		{
			hashSet.Add(item);
		}
		dqrkisStrings = StrongCheatStrings;
		foreach (string text in dqrkisStrings)
		{
			if (text.Length >= 7)
			{
				hashSet.Add(text);
			}
		}
		dqrkisStrings = BannedStrings;
		foreach (string text2 in dqrkisStrings)
		{
			if (text2.Length >= 7)
			{
				hashSet.Add(text2);
			}
		}
		return new List<string>(hashSet).ToArray();
	}

	private static bool IsRemapCachePath(string fullPath)
	{
		string low = fullPath.Replace('/', '\\').ToLowerInvariant();
		return RemapCacheDirs.Any((string d) => low.Contains(d));
	}

	private static string NormalizeJarName(string fileName)
	{
		return Regex.Replace(Regex.Replace(Path.GetFileNameWithoutExtension(fileName).ToLowerInvariant(), "[-_](mapped|remapped|refmap|connector|deobf|dev)$", ""), "[-_][0-9a-f]{8,}$", "");
	}

	private static List<FileInfo> FilterRemapDuplicates(List<FileInfo> jars)
	{
		HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (FileInfo jar in jars)
		{
			if (!IsExe(jar.FullName) && !IsRemapCachePath(jar.FullName))
			{
				hashSet.Add(NormalizeJarName(jar.Name));
			}
		}
		List<FileInfo> list = new List<FileInfo>(jars.Count);
		foreach (FileInfo jar2 in jars)
		{
			if (IsExe(jar2.FullName) || !IsRemapCachePath(jar2.FullName) || !hashSet.Contains(NormalizeJarName(jar2.Name)))
			{
				list.Add(jar2);
			}
		}
		return list;
	}

	private static string RemapNote(string fullPath)
	{
		if (!IsRemapCachePath(fullPath))
		{
			return "";
		}
		return "  ⚠ только в processedMods (в mods мода нет)";
	}

	private static string GuessProcessedSource(string fileName)
	{
		string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(fileName);
		fileNameWithoutExtension = Regex.Replace(fileNameWithoutExtension, "\\+[0-9a-fA-F]{6,}", "");
		string text;
		do
		{
			text = fileNameWithoutExtension;
			fileNameWithoutExtension = Regex.Replace(fileNameWithoutExtension, "-[0-9a-fA-F]{8,}$", "");
		}
		while (fileNameWithoutExtension != text);
		fileNameWithoutExtension = Regex.Replace(fileNameWithoutExtension, "[-_](mapped|remapped|refmap|connector|deobf|dev)$", "", RegexOptions.IgnoreCase);
		if (fileNameWithoutExtension.Length <= 0)
		{
			return fileName;
		}
		return fileNameWithoutExtension;
	}

	private string LoadedNote(string fullPath)
	{
		if (!_loadedJars.Contains(fullPath))
		{
			return "";
		}
		return "  ▶ загружен в игру";
	}

	private static readonly string AppVersion = typeof(Form1).Assembly.GetName().Version!.ToString(2);

	public Form1()
	{
		Http.DefaultRequestHeaders.UserAgent.ParseAdd($"R-check/{AppVersion} (github.com/rodya61/R-check)");
		
		CurseForge.AppDataDirProvider = AppDataDir;
		LoadVerifiedCache();
		base.FormClosing += delegate
		{
			_scan?.Cancel();
			SaveVerifiedCache();
		};
		SuspendLayout();
		BuildUI();
		AutoScaleDimensions = new SizeF(96, 96);
		AutoScaleMode = AutoScaleMode.Dpi;
		ResumeLayout(true);

		var workArea = Screen.FromControl(this).WorkingArea;
		MinimumSize = new Size(Math.Min(Px(960), workArea.Width), Math.Min(Px(620), workArea.Height));
		if (workArea.Height < Px(780) || workArea.Width < Px(1180))
			WindowState = FormWindowState.Maximized;
	}

	// WinForms scales control bounds; owner-drawn content and resize handlers use device pixels.
	private int Px(int units) => LogicalToDeviceUnits(units);

	private static void EnableFormDrag(Control ctl, Form form)
	{
		ctl.MouseDown += delegate(object? _, MouseEventArgs e)
		{
			if (e.Button == MouseButtons.Left)
			{
				ReleaseCapture();
				SendMessage(form.Handle, 161, 2, IntPtr.Zero);
			}
		};
	}

	protected override void OnHandleCreated(EventArgs e)
	{
		base.OnHandleCreated(e);
		try
		{
			int attrValue = 1;
			DwmSetWindowAttribute(base.Handle, 20, ref attrValue, 4);
		}
		catch
		{
		}
	}

	[DllImport("dwmapi.dll")]
	private static extern int DwmSetWindowAttribute(nint hwnd, int attr, ref int attrValue, int attrSize);

	protected override void OnPaintBackground(PaintEventArgs e)
	{
		C.PaintBackdrop(e.Graphics, this);
	}

	private void BuildUI()
	{
		Text = "R-check";
		base.Size = new Size(1160, 760);
		try
		{
			using Stream stream = typeof(Form1).Assembly.GetManifestResourceStream("app.ico");
			if (stream != null)
			{
				base.Icon = new Icon(stream);
			}
		}
		catch
		{
		}
		if (base.Icon == null)
		{
			try
			{
				Icon icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
				if (icon != null)
				{
					base.Icon = (Icon)icon.Clone();
				}
			}
			catch
			{
			}
		}
		BackColor = C.Bg;
		ForeColor = C.T1;
		base.FormBorderStyle = FormBorderStyle.None;
		base.StartPosition = FormStartPosition.CenterScreen;
		Font = new Font("Segoe UI", 9.5f);
		var topBar = new Backdrop { Dock = DockStyle.Top, Height = 53 };
		var nav = BuildNavigation(topBar);
		var btnSettings = nav.Settings;
		FlatBtn btnMin = new FlatBtn("", C.Input, C.T1, C.NavHover)
		{
			Size = new Size(34, 32),
			ChromeButton = true,
			AccessibleName = "Свернуть",
			Glyph = ChromeGlyph.Minimize
		};
		FlatBtn btnMax = new FlatBtn("", C.Input, C.T1, C.NavHover)
		{
			Size = new Size(34, 32),
			ChromeButton = true,
			AccessibleName = "Развернуть или восстановить",
			Glyph = ChromeGlyph.Maximize
		};
		FlatBtn btnClose = new FlatBtn("", C.Input, C.T1, Color.FromArgb(176, 53, 78))
		{
			Size = new Size(34, 32),
			ChromeButton = true,
			AccessibleName = "Закрыть",
			Glyph = ChromeGlyph.Close
		};
		_btnClear = new FlatBtn("Очистить", C.Input, C.T1, C.NavHover) { Symbol = "\uE74D" };
		topBar.Controls.Add(btnMin);
		topBar.Controls.Add(btnMax);
		topBar.Controls.Add(btnClose);
		topBar.Resize += delegate
		{
			LayoutTopBar();
		};
		LayoutTopBar();
		ContextMenuStrip settingsMenu = new ContextMenuStrip
		{
			BackColor = C.Card,
			ForeColor = C.T1,
			ShowImageMargin = false
		};
		settingsMenu.Renderer = new DarkMenuRenderer();
		ToolStripMenuItem toolStripMenuItem = new ToolStripMenuItem("Очистить результаты")
		{
			BackColor = C.Card,
			ForeColor = C.T1,
			Font = new Font("Segoe UI", 9.5f)
		};
		ToolStripMenuItem toolStripMenuItem2 = new ToolStripMenuItem("Сохранить отчёт…")
		{
			BackColor = C.Card,
			ForeColor = C.T1,
			Font = new Font("Segoe UI", 9.5f)
		};
		ToolStripMenuItem toolStripMenuItem3 = new ToolStripMenuItem("Сортировка")
		{
			BackColor = C.Card,
			ForeColor = C.T1,
			Font = new Font("Segoe UI", 9.5f)
		};
		toolStripMenuItem3.DropDown = new ToolStripDropDownMenu
		{
			BackColor = C.Card,
			ForeColor = C.T1,
			ShowImageMargin = false,
			Renderer = new DarkMenuRenderer()
		};
		toolStripMenuItem3.DropDownItems.Add(SortItem("По названию (А→Я)", 0, asc: true));
		toolStripMenuItem3.DropDownItems.Add(SortItem("По названию (Я→А)", 0, asc: false));
		toolStripMenuItem3.DropDownItems.Add(SortItem("По весу (большие сверху)", 3, asc: false));
		toolStripMenuItem3.DropDownItems.Add(SortItem("По весу (маленькие сверху)", 3, asc: true));
		toolStripMenuItem3.DropDownItems.Add(SortItem("По источнику", 2, asc: true));
		toolStripMenuItem.Click += delegate
		{
			ClearOutput();
		};
		toolStripMenuItem2.Click += delegate
		{
			SaveReport();
		};
		ToolStripMenuItem toolStripMenuItem4 = new ToolStripMenuItem("О R-check")
		{
			BackColor = C.Card,
			ForeColor = C.AccHov,
			Font = new Font("Segoe UI", 9.5f)
		};
		toolStripMenuItem4.Click += delegate
		{
			MessageBox.Show(this, $"R-check {AppVersion}  ·  Проверка модов Minecraft\n\n" +
				"Проверяйте файлы JAR, просматривайте классы и сравнивайте моды с оригиналами на Modrinth.\n\n" +
				"Ctrl+F — поиск в результатах\nEsc — отмена проверки или сброс фильтров\n\n" +
				"Совпадение сигнатуры — повод проверить файл вручную.",
				"О R-check", MessageBoxButtons.OK, MessageBoxIcon.Information);
		};
		ToolStripMenuItem miCfKey = new ToolStripMenuItem("Ключ CurseForge…")
		{
			BackColor = C.Card,
			ForeColor = C.T1,
			Font = new Font("Segoe UI", 9.5f)
		};
		RefreshCfKeyLabel();
		miCfKey.Click += delegate
		{
			AskCurseForgeKey();
			RefreshCfKeyLabel();
		};
		ToolStripMenuItem miOnlyLoaded = new ToolStripMenuItem("Только загруженные в игру моды")
		{
			BackColor = C.Card,
			ForeColor = C.T1,
			Font = new Font("Segoe UI", 9.5f),
			CheckOnClick = true,
			Checked = false
		};
		miOnlyLoaded.CheckedChanged += delegate
		{
			_onlyLoadedMods = miOnlyLoaded.Checked;
			_btnPC.Enabled = _btnBrowse.Enabled = _pathBox.Enabled = !_onlyLoadedMods;
			_btnScan.Text = _onlyLoadedMods ? "Загруженные" : "Проверить";
			_pbLbl.Text = _onlyLoadedMods ? "Только моды активной игры" : "Готово к проверке";
		};
		settingsMenu.Opening += (_, _) =>
		{
			miOnlyLoaded.Enabled = toolStripMenuItem.Enabled = _scan == null;
			toolStripMenuItem2.Enabled = _report.Enabled;
		};
		settingsMenu.Items.Add(miOnlyLoaded);
		settingsMenu.Items.Add(miCfKey);
		settingsMenu.Items.Add(new ToolStripSeparator());
		settingsMenu.Items.Add(toolStripMenuItem3);
		settingsMenu.Items.Add(toolStripMenuItem2);
		settingsMenu.Items.Add(toolStripMenuItem);
		settingsMenu.Items.Add(new ToolStripSeparator());
		settingsMenu.Items.Add(toolStripMenuItem4);
		btnSettings.Click += delegate
		{
			settingsMenu.Show(btnSettings, new Point(0, -4), ToolStripDropDownDirection.AboveRight);
		};
		EnableFormDrag(topBar, this);
		topBar.MouseDoubleClick += delegate
		{
			base.WindowState = ((base.WindowState != FormWindowState.Maximized) ? FormWindowState.Maximized : FormWindowState.Normal);
		};
		btnMin.Click += delegate
		{
			base.WindowState = FormWindowState.Minimized;
		};
		btnMax.Click += delegate
		{
			base.WindowState = ((base.WindowState != FormWindowState.Maximized) ? FormWindowState.Maximized : FormWindowState.Normal);
		};
		btnClose.Click += delegate
		{
			Close();
		};
		BackdropTable tbl = new BackdropTable
		{
			Dock = DockStyle.Fill,
			BackColor = C.Bg,
			ColumnCount = 1,
			RowCount = 5,
			Padding = new Padding(28, 0, 28, 24)
		};
		tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
		tbl.RowStyles.Add(new RowStyle(SizeType.Absolute, 106f));
		tbl.RowStyles.Add(new RowStyle(SizeType.Absolute, 16f));
		tbl.RowStyles.Add(new RowStyle(SizeType.Absolute, 100f));
		tbl.RowStyles.Add(new RowStyle(SizeType.Absolute, 16f));
		tbl.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
		Panel statsPanel = new Panel
		{
			Dock = DockStyle.Fill,
			Margin = Padding.Empty,
			BackColor = Color.Transparent
		};
		Panel cV = MakeCard("Известные", C.Green, out _lV);
		Panel cU = MakeCard("Неизвестны", C.Orange, out _lU);
		Panel cC = MakeCard("Сигнатуры", C.Red, out _lC);
		Panel cB = MakeCard("Запрещены", C.Blocked, out _lB);
		statsPanel.Controls.AddRange([cB, cC, cU, cV]);
		statsPanel.Resize += delegate
		{
			DoStatsLayout();
		};
		DoStatsLayout();
		Panel pathPanel = new Panel
		{
			Dock = DockStyle.Top,
			Height = 38,
			BackColor = Color.Transparent
		};
		_pathBox = new RoundInput
		{
			Height = 32,
			Cursor = Cursors.IBeam
		};
		_pathBox.Box.PlaceholderText = "Папка или файл JAR / EXE";
		_pathBox.Box.Margin = new Padding(36, 0, 12, 0);
		_pathBox.Paint += (_, e) => DrawFolder(e.Graphics, Px(11), Px(10), Px(16), C.Faint);
		_btnBrowse = new FlatBtn("Обзор…", C.Input, C.T1, C.NavHover);
		_btnScan = new FlatBtn("Проверить", C.T1, C.Bg, Color.White)
		{
			Symbol = "\uE768",
			Primary = true
		};
		Panel scanPcRow = new Panel
		{
			Dock = DockStyle.Top,
			Height = 30,
			BackColor = Color.Transparent
		};
		_btnPC = new FlatBtn("Все диски", C.Input, C.T1, C.NavHover)
		{
			Symbol = "\uEDA2"
		};
		_pb = new GlowProgress
		{
			Maximum = 100,
			Value = 0
		};
		_pbLbl = new Label
		{
			AutoEllipsis = true,
			ForeColor = C.T2,
			Font = new Font("Segoe UI", 9f),
			AutoSize = false,
			Height = 20,
			BackColor = Color.Transparent,
			TextAlign = ContentAlignment.MiddleLeft
		};
		var header = new Backdrop { Dock = DockStyle.Top, Height = 98 };
		var heading = new Label
		{
			Font = new Font("Segoe UI Semibold", 18f), AutoSize = true,
			Text = nav.Scan.Text, Location = new Point(24, 18)
		};
		var subtitle = new Label
		{
			Text = "Поиск и анализ модов Minecraft", AutoSize = true, ForeColor = C.Faint,
			Location = new Point(26, 56)
		};
		header.Controls.AddRange([heading, subtitle, _btnScan, _btnPC]);
		header.Resize += (_, _) =>
		{
			_btnPC.SetBounds(header.Width - Px(144), Px(30), Px(116), Px(36));
			_btnScan.SetBounds(_btnPC.Left - Px(142), Px(30), Px(134), Px(36));
		};
		var modes = BuildModeSelector();
		pathPanel.Controls.AddRange([_pathBox, _btnBrowse, modes]);
		pathPanel.Resize += (_, _) => DoPathLayout();
		DoPathLayout();
		scanPcRow.Controls.AddRange([_pb, _pbLbl]);
		scanPcRow.Resize += delegate
		{
			DoPbLayout();
		};
		DoPbLayout();
		CardPanel cardPanel3 = new CardPanel
		{
			Dock = DockStyle.Fill,
			Margin = Padding.Empty,
			Padding = new Padding(6, 1, 6, 7)
		};
		_out = new RichTextBox
		{
			Height = 26,
			Dock = DockStyle.Bottom,
			Visible = false,
			BackColor = C.Card,
			ForeColor = C.T2,
			Font = new Font("Segoe UI", 9f),
			ReadOnly = true,
			BorderStyle = BorderStyle.None,
			ScrollBars = RichTextBoxScrollBars.None,
			Padding = new Padding(12, 6, 12, 0)
		};
		_resultsLv = new DarkListView
		{
			Dock = DockStyle.Fill,
			BackColor = C.Card,
			ForeColor = C.T1,
			Font = new Font("Segoe UI", 9f),
			BorderStyle = BorderStyle.None,
			View = View.Details,
			FullRowSelect = true,
			GridLines = false,
			HideSelection = false,
			AllowColumnReorder = true,
			OwnerDraw = true,
			HeaderStyle = ColumnHeaderStyle.Clickable
		};
		_resultsLv.Columns.Add("Мод", Px(196), HorizontalAlignment.Left);
		_resultsLv.Columns.Add("Путь", Px(174), HorizontalAlignment.Left);
		_resultsLv.Columns.Add("Источник", Px(96), HorizontalAlignment.Left);
		_resultsLv.Columns.Add("Размер", Px(80), HorizontalAlignment.Right);
		_resultsLv.Columns.Add("Подробности", Px(160), HorizontalAlignment.Left);
		_resultsLv.Resize += delegate
		{
			ResizeDetailsColumn();
		};
		base.Shown += delegate
		{
			_btnScan.Focus();
			ResizeDetailsColumn();
		};
		const TextFormatFlags rowText = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
			TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
		_resultsLv.DrawColumnHeader += delegate(object? _, DrawListViewColumnHeaderEventArgs e)
		{
			Graphics graphics = e.Graphics;
			using (SolidBrush brush = new SolidBrush(C.HeaderBg))
			{
				graphics.FillRectangle(brush, e.Bounds);
			}
			using Pen pen = new Pen(C.Border);
			graphics.DrawLine(pen, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
			if (e.ColumnIndex < _resultsLv.Columns.Count - 1)
			{
				graphics.DrawLine(pen, e.Bounds.Right - 1, e.Bounds.Top, e.Bounds.Right - 1, e.Bounds.Bottom);
			}
			var bounds = Rectangle.Inflate(e.Bounds, -Px(8), 0);
			if (bounds.Width > 0)
				TextRenderer.DrawText(graphics, e.Header?.Text, LvColHdrFont, bounds, C.T2, rowText | TextFormatFlags.EndEllipsis);
			if (e.ColumnIndex == _resultsLv.Columns.Count - 1)
			{
				_resultsLv.FillRightGap(graphics, e.Bounds.Height, C.HeaderBg);
			}
		};
		_resultsLv.DrawItem += delegate(object? _, DrawListViewItemEventArgs e)
		{
			e.DrawDefault = false;
			if (e.Item?.Tag is string text && text.StartsWith("hdr:"))
			{
				string text2 = text;
				string id = text2.Substring(4, text2.Length - 4);
				ResultSection resultSection = _resultSections.FirstOrDefault((ResultSection s) => s.Id == id);
				if (resultSection != null)
				{
					Graphics graphics = e.Graphics;
					int num3 = 3;
					Rectangle r = new Rectangle(6, e.Bounds.Y + num3, _resultsLv.ClientSize.Width - 12, e.Bounds.Height - num3 * 2);
					Color color = Color.FromArgb(16, resultSection.Color.R, resultSection.Color.G, resultSection.Color.B);
					graphics.FillRectangle(C.CardBrush, 0, e.Bounds.Y, _resultsLv.ClientSize.Width, e.Bounds.Height);
					if (r.Width > 4 && r.Height > 4)
					{
						using GraphicsPath path = C.RoundRect(r, 6);
						using (SolidBrush brush = new SolidBrush(color))
						{
							graphics.FillPath(brush, path);
						}
						string text3 = resultSection.Collapsed ? "▶" : "▼";
						string title = resultSection.Title;
						if (resultSection.VisibleCount != resultSection.Rows.Count)
							title = title.Replace($"({resultSection.Rows.Count})", $"({resultSection.VisibleCount} из {resultSection.Rows.Count})");
						TextRenderer.DrawText(graphics, text3 + "  " + title, LvSecHdrFont, Rectangle.Inflate(r, -Px(8), 0),
							resultSection.Color, rowText | TextFormatFlags.EndEllipsis);
					}
					C.FillListViewGap(graphics, _resultsLv, e.Bounds, C.Card);
				}
			}
		};
		_resultsLv.DrawSubItem += delegate(object? _, DrawListViewSubItemEventArgs e)
		{
			if (e.Item == null || e.SubItem == null || (e.Item.Tag is string text && text.StartsWith("hdr:")))
			{
				return;
			}
			Graphics graphics = e.Graphics;
			bool selected = e.Item.Selected;
			Color color = (((e.ItemIndex & 1) == 0) ? C.Card : C.RowAlt);
			if (selected)
			{
				using var highlight = new SolidBrush(C.NavActive);
				graphics.FillRectangle(highlight, e.Bounds);
			}
			else
			{
				graphics.FillRectangle((color == C.Card) ? C.CardBrush : C.RowAltBrush, e.Bounds);
			}
			if (e.ColumnIndex == 0)
			{
				Color baseColor = ((e.SubItem.ForeColor != Color.Empty && e.SubItem.ForeColor != SystemColors.WindowText) ? e.SubItem.ForeColor : C.T1);
				using SolidBrush brush = new SolidBrush(Color.FromArgb(140, baseColor));
				graphics.FillRectangle(brush, new Rectangle(e.Bounds.X, e.Bounds.Y + 3, 3, e.Bounds.Height - 6));
			}
			Color color2 = ((e.SubItem.ForeColor != Color.Empty && e.SubItem.ForeColor != SystemColors.WindowText) ? e.SubItem.ForeColor : C.T1);
			if (selected)
			{
				color2 = Color.White;
			}
			var bounds = Rectangle.Inflate(e.Bounds, -Px(8), 0);
			if (bounds.Width > 0)
				TextRenderer.DrawText(graphics, e.SubItem.Text, _resultsLv.Font, bounds, color2,
					rowText | (e.ColumnIndex == 1 ? TextFormatFlags.PathEllipsis : TextFormatFlags.EndEllipsis));
			C.FillListViewGap(graphics, _resultsLv, e.Bounds, selected ? C.Card : color);
		};
		_resultsLv.ColumnWidthChanged += delegate
		{
			ResizeDetailsColumn();
			_resultsLv.Invalidate();
			_resultsLv.InvalidateHeader();
			_resultsLv.HideHorzScroll();
		};
		_resultsLv.ColumnClick += delegate(object? _, ColumnClickEventArgs e)
		{
			SortByColumn(e.Column);
		};
		ToolTip tip = new ToolTip
		{
			AutoPopDelay = 8000,
			InitialDelay = 300,
			ReshowDelay = 200
		};
		ContextMenuStrip ctxMenu = new ContextMenuStrip
		{
			BackColor = C.Card,
			ForeColor = C.T1,
			ShowImageMargin = false
		};
		ctxMenu.Renderer = new DarkMenuRenderer();
		ToolStripMenuItem toolStripMenuItem5 = new ToolStripMenuItem("Открыть папку")
		{
			BackColor = C.Card,
			ForeColor = C.T1,
			Font = new Font("Segoe UI", 9.5f)
		};
		ToolStripMenuItem toolStripMenuItem6 = new ToolStripMenuItem("Просмотреть байткод")
		{
			BackColor = C.Card,
			ForeColor = C.T1,
			Font = new Font("Segoe UI", 9.5f)
		};
		ToolStripMenuItem toolStripMenuItem7 = new ToolStripMenuItem("Проверить на оригинальность")
		{
			BackColor = C.Card,
			ForeColor = C.T1,
			Font = new Font("Segoe UI", 9.5f)
		};
		ToolStripMenuItem toolStripMenuItem8 = new ToolStripMenuItem("Копировать путь")
		{
			BackColor = C.Card,
			ForeColor = C.T1,
			Font = new Font("Segoe UI", 9.5f)
		};
		ResultRow? _ctxTarget = null;
		var showMatches = new ToolStripMenuItem("Показать совпадения", null, (_, _) =>
		{
			if (_ctxTarget?.Matches is { } matches) OpenFindings(matches);
		}) { Font = toolStripMenuItem5.Font };
		ctxMenu.Items.Add(showMatches);
		ctxMenu.Items.Add(toolStripMenuItem5);
		ctxMenu.Items.Add(toolStripMenuItem6);
		ctxMenu.Items.Add(toolStripMenuItem7);
		ctxMenu.Items.Add(new ToolStripSeparator());
		ctxMenu.Items.Add(toolStripMenuItem8);
		_resultsLv.KeyDown += (_, e) =>
		{
			if (e.KeyCode == Keys.Enter && _resultsLv.FocusedItem?.Tag is ResultRow { Matches: { } matches })
			{
				e.SuppressKeyPress = true;
				OpenFindings(matches);
			}
		};
		_resultsLv.MouseMove += delegate(object? _, MouseEventArgs e)
		{
			ListViewHitTestInfo listViewHitTestInfo = _resultsLv.HitTest(e.Location);
			if (listViewHitTestInfo.Item?.Tag is string text && text.StartsWith("hdr:"))
			{
				_resultsLv.Cursor = Cursors.Hand;
				tip.SetToolTip(_resultsLv, "Нажмите, чтобы свернуть или раскрыть");
			}
			else
			{
				_resultsLv.Cursor = listViewHitTestInfo.Item?.Tag is ResultRow { Matches: not null } ? Cursors.Hand : Cursors.Default;
				if (listViewHitTestInfo.Item?.Tag is ResultRow row && listViewHitTestInfo.SubItem != null)
				{
					string text2 = listViewHitTestInfo.SubItem.Text;
					int num3 = listViewHitTestInfo.Item.SubItems.IndexOf(listViewHitTestInfo.SubItem);
					tip.SetToolTip(_resultsLv, num3 == 1 ? row.FullPath : row.Matches == null ? text2
						: IsExe(row.FullPath) ? "Показать причину обнаружения EXE"
						: $"Открыть совпадения ({row.Matches.Hints.Count}) и код класса");
				}
				else
				{
					tip.SetToolTip(_resultsLv, "");
				}
			}
		};
		_resultsLv.MouseClick += delegate(object? _, MouseEventArgs e)
		{
			if (e.Button == MouseButtons.Left && _resultsLv.HitTest(e.Location).Item?.Tag is string text && text.StartsWith("hdr:"))
			{
				string text2 = text;
				string id = text2.Substring(4, text2.Length - 4);
				ResultSection resultSection = _resultSections.FirstOrDefault((ResultSection s) => s.Id == id);
				if (resultSection != null)
				{
					int top = _resultsLv.TopItem?.Index ?? 0;
					resultSection.Collapsed = !resultSection.Collapsed;
					RefreshResultList();
					if (top < _resultsLv.Items.Count) _resultsLv.TopItem = _resultsLv.Items[top];
				}
			}
			else if (e.Button == MouseButtons.Left && _resultsLv.HitTest(e.Location).Item?.Tag is ResultRow { Matches: { } matches })
			{
				OpenFindings(matches);
			}
			else if (e.Button == MouseButtons.Right)
			{
				ListViewHitTestInfo listViewHitTestInfo = _resultsLv.HitTest(e.Location);
				if (listViewHitTestInfo.Item?.Tag is ResultRow row)
				{
					_ctxTarget = row;
					showMatches.Visible = row.Matches != null;
					toolStripMenuItem6.Visible = toolStripMenuItem7.Visible = !IsExe(row.FullPath);
					listViewHitTestInfo.Item.Selected = true;
					ctxMenu.Show(_resultsLv, e.Location);
				}
			}
		};
		_resultsLv.MouseDoubleClick += delegate(object? _, MouseEventArgs e)
		{
			ListViewHitTestInfo listViewHitTestInfo = _resultsLv.HitTest(e.Location);
			if (e.Button == MouseButtons.Left && listViewHitTestInfo.Item?.Tag is ResultRow { Matches: null })
			{
				string text2 = ((listViewHitTestInfo.Item.SubItems.Count > 1) ? listViewHitTestInfo.Item.SubItems[1].Text : "");
				if (Directory.Exists(text2))
				{
					Process.Start("explorer.exe", text2);
				}
				else if (!string.IsNullOrEmpty(text2))
				{
					Process.Start("explorer.exe", "/select,\"" + text2 + "\"");
				}
			}
		};
		toolStripMenuItem5.Click += delegate
		{
			if (_ctxTarget != null)
			{
				string text = _ctxTarget.FullPath;
				if (!string.IsNullOrEmpty(text))
				{
					try
					{
						if (File.Exists(text))
						{
							Process.Start("explorer.exe", "/select,\"" + text + "\"");
						}
						else
						{
							string text2 = Path.GetDirectoryName(text) ?? "";
							if (Directory.Exists(text2))
							{
								Process.Start("explorer.exe", text2);
							}
						}
					}
					catch
					{
					}
				}
			}
		};
		toolStripMenuItem6.Click += delegate
		{
			if (_ctxTarget != null)
			{
				string text = _ctxTarget.FullPath;
				if (string.IsNullOrEmpty(text) || !File.Exists(text))
				{
					Append("  Файл не найден: " + text + "\n", C.Red);
				}
				else
				{
					OpenInBytecodeViewer(text);
				}
			}
		};
		toolStripMenuItem7.Click += delegate
		{
			if (_ctxTarget != null)
			{
				string text = _ctxTarget.FullPath;
				if (string.IsNullOrEmpty(text) || !File.Exists(text))
				{
					Append("  Файл не найден: " + text + "\n", C.Red);
				}
				else
				{
					OpenInOriginalityCheck(text);
				}
			}
		};
		toolStripMenuItem8.Click += delegate
		{
			if (_ctxTarget != null)
			{
				string text = _ctxTarget.FullPath;
				if (!string.IsNullOrEmpty(text))
				{
					try
					{
						Clipboard.SetText(text);
					}
					catch
					{
					}
				}
			}
		};
		_emptyHint = new Label
		{
			Dock = DockStyle.Fill,
			BackColor = Color.Transparent,
			ForeColor = C.T2,
			Font = new Font("Segoe UI", 10f),
			TextAlign = ContentAlignment.MiddleCenter,
			Cursor = Cursors.Hand
		};
		cardPanel3.Controls.Add(_emptyHint);
		cardPanel3.Controls.Add(_resultsLv);
		cardPanel3.Controls.Add(_out);
		ConfigureDashboard(cardPanel3, tip);
		_resultsLv.Visible = false;
		CardPanel cardPanel4 = new CardPanel
		{
			Dock = DockStyle.Fill,
			Margin = Padding.Empty,
			Padding = new Padding(18, 18, 18, 10)
		};
		cardPanel4.Controls.Add(scanPcRow);
		cardPanel4.Controls.Add(pathPanel);
		tbl.Controls.Add(statsPanel, 0, 0);
		tbl.Controls.Add(cardPanel4, 0, 2);
		tbl.Controls.Add(cardPanel3, 0, 4);
		Panel bcvPanel = BuildBcvPanel();
		bcvPanel.Visible = false;
		Panel cmpPanel = BuildComparePanel();
		cmpPanel.Visible = false;
		Backdrop backdrop3 = new Backdrop
		{
			Dock = DockStyle.Fill,
			BackColor = C.Bg,
			Padding = new Padding(0, 0, 0, 0)
		};
		backdrop3.Controls.Add(cmpPanel);
		backdrop3.Controls.Add(bcvPanel);
		backdrop3.Controls.Add(tbl);
		base.Controls.Add(backdrop3);
		base.Controls.Add(header);
		base.Controls.Add(topBar);
		base.Controls.Add(nav.Group);
		_showBcvAction = ShowBCV;
		_showCompareAction = ShowCompare;
		nav.Scan.Click += (_, _) => ShowAnalyzer();
		nav.Compare.Click += (_, _) => ShowCompare();
		nav.Code.Click += (_, _) => ShowBCV();
		_btnBrowse.Click += delegate
		{
			using FolderBrowserDialog folderBrowserDialog = new FolderBrowserDialog();
			if (folderBrowserDialog.ShowDialog() == DialogResult.OK)
			{
				_pathBox.Box.Text = folderBrowserDialog.SelectedPath;
			}
		};
		_btnScan.Click += async delegate
		{
			if (_scan != null)
			{
				_scan.Cancel();
				_btnScan.Enabled = false;
				_pbLbl.Text = "Остановка…";
				return;
			}
			string text = _pathBox.Box.Text.Trim().Trim('"');
			if (_onlyLoadedMods)
			{
				ClearOutput();
				await RunScan("", false);
			}
			else if (string.IsNullOrEmpty(text))
			{
				_btnBrowse.PerformClick();
			}
			else if (!Directory.Exists(text) && !IsScanFile(text))
			{
				SetPb(0, "Укажите папку, JAR или EXE");
				_pathBox.Box.Focus();
			}
			else
			{
				ClearOutput();
				await RunScan(text, wholePc: false);
			}
		};
		_btnPC.Click += async delegate
		{
			ClearOutput();
			await RunScan("", wholePc: true);
		};
		_btnClear.Click += delegate
		{
			ClearOutput();
		};
		void Activate(string tool)
		{
			tbl.Visible = tool == "analyzer";
			bcvPanel.Visible = tool == "bcv";
			cmpPanel.Visible = tool == "cmp";
			if (bcvPanel.Visible)
			{
				bcvPanel.BringToFront();
			}
			if (cmpPanel.Visible)
			{
				cmpPanel.BringToFront();
			}
			nav.Scan.Selected = tool == "analyzer";
			nav.Compare.Selected = tool == "cmp";
			nav.Code.Selected = tool == "bcv";
			_btnPC.Visible = _btnScan.Visible = nav.Scan.Selected;
			heading.Text = nav.Scan.Selected ? nav.Scan.Text : nav.Code.Selected ? nav.Code.Text : nav.Compare.Text;
			subtitle.Text = tool switch
			{
				"bcv" => "Просмотр классов и ресурсов архива",
				"cmp" => "Сверка с оригиналом на Modrinth",
				_ => "Поиск и анализ модов Minecraft"
			};
		}
		void DoPathLayout()
		{
			modes.Left = pathPanel.Width - modes.Width;
			_btnBrowse.SetBounds(modes.Left - Px(108), 0, Px(92), Px(36));
			_pathBox.SetBounds(0, 0, Math.Max(Px(60), _btnBrowse.Left - Px(8)), Px(36));
		}
		void DoPbLayout()
		{
			int textWidth = Math.Clamp(scanPcRow.Width / 3, Px(220), Px(320));
			_pbLbl.SetBounds(0, Px(7), textWidth, Px(22));
			_pb.SetBounds(textWidth + Px(6), Px(16), Math.Max(10, scanPcRow.Width - textWidth - Px(6)), Px(5));
		}
		void DoStatsLayout()
		{
			int gap = Px(16);
			Panel[] cards = [cV, cU, cC, cB];
			for (int i = 0; i < cards.Length; i++)
			{
				int left = i * (statsPanel.Width + gap) / cards.Length;
				int right = (i + 1) * (statsPanel.Width + gap) / cards.Length - gap;
				cards[i].SetBounds(left, 0, right - left, statsPanel.Height);
			}
		}
		void LayoutTopBar()
		{
			btnClose.Location = new Point(topBar.Width - Px(48), Px(10));
			btnMax.Location = new Point(topBar.Width - Px(86), Px(10));
			btnMin.Location = new Point(topBar.Width - Px(124), Px(10));
		}
		void RefreshCfKeyLabel()
		{
			miCfKey.Text = (CurseForge.HasKey ? "Ключ CurseForge: закреплён ✓" : "Ключ CurseForge…");
			miCfKey.ForeColor = (CurseForge.HasKey ? C.Green : C.T1);
		}
		void ResizeDetailsColumn()
		{
			if (!_sizingColumns && _resultsLv.Columns.Count >= 5)
			{
				int num3 = 0;
				for (int i = 0; i < 4; i++)
				{
					num3 += _resultsLv.Columns[i].Width;
				}
				int num4 = _resultsLv.ClientSize.Width - num3;
				if (num4 < 40)
				{
					num4 = 40;
				}
				if (_resultsLv.Columns[4].Width != num4)
				{
					_sizingColumns = true;
					try
					{
						_resultsLv.Columns[4].Width = num4;
					}
					finally
					{
						_sizingColumns = false;
					}
				}
			}
		}
		void ShowAnalyzer()
		{
			Activate("analyzer");
		}
		void ShowBCV()
		{
			Activate("bcv");
			_ = EnsureJavaReadyAsync(delegate(string s)
			{
				if (_bcvStatus != null)
				{
					SetLabelText(_bcvStatus, s);
				}
			});
		}
		void ShowCompare()
		{
			Activate("cmp");
		}
		ToolStripMenuItem SortItem(string text, int col, bool asc)
		{
			ToolStripMenuItem toolStripMenuItem9 = new ToolStripMenuItem(text);
			toolStripMenuItem9.BackColor = C.Card;
			toolStripMenuItem9.ForeColor = C.T1;
			toolStripMenuItem9.Font = new Font("Segoe UI", 9.5f);
			toolStripMenuItem9.Click += delegate
			{
				SortSet(col, asc);
			};
			return toolStripMenuItem9;
		}
	}

	private void AskCurseForgeKey()
	{
		Form dlg = new Form
		{
			Text = "Ключ CurseForge",
			ClientSize = new Size(540, 192),
			StartPosition = FormStartPosition.CenterParent,
			FormBorderStyle = FormBorderStyle.FixedDialog,
			MaximizeBox = false,
			MinimizeBox = false,
			BackColor = C.Card,
			ForeColor = C.T1,
			Font = new Font("Segoe UI", 9.5f)
		};
		try
		{
			Label label = new Label
			{
				Text = "Необязательно. Половина модов лежит только на CurseForge - без ключа\nих сверить нельзя, они остаются в Unknown, хотя на самом деле известны.\nПолучить бесплатно: console.curseforge.com → API Keys (без карты).\nХранится локально на этом ПК, никуда кроме api.curseforge.com не уходит.",
				ForeColor = C.T2,
				Dock = DockStyle.Top,
				Height = 78,
				Padding = new Padding(14, 12, 14, 0)
			};
			TextBox box = new TextBox
			{
				Text = (CurseForge.ApiKey ?? ""),
				UseSystemPasswordChar = true,
				BackColor = C.Input,
				ForeColor = C.T1,
				BorderStyle = BorderStyle.FixedSingle,
				Location = new Point(14, 90),
				Width = 512
			};
			FlatBtn flatBtn = new FlatBtn("Сохранить", C.Accent, C.Bg, C.AccHov)
			{
				Size = new Size(120, 32),
				Location = new Point(292, 130),
				Primary = true
			};
			FlatBtn flatBtn2 = new FlatBtn("Отмена", C.Input, C.T1, C.NavHover)
			{
				Size = new Size(110, 32),
				Location = new Point(416, 130)
			};
			flatBtn.Click += delegate
			{
				CurseForge.SaveKey(box.Text);
				dlg.DialogResult = DialogResult.OK;
			};
			flatBtn2.Click += delegate
			{
				dlg.DialogResult = DialogResult.Cancel;
			};
			dlg.SuspendLayout();
			dlg.Controls.AddRange([box, flatBtn, flatBtn2, label]);
			dlg.AutoScaleDimensions = new SizeF(96, 96);
			dlg.AutoScaleMode = AutoScaleMode.Dpi;
			dlg.ResumeLayout(true);
			dlg.AcceptButton = flatBtn;
			dlg.ShowDialog(this);
			if (CurseForge.HasKey)
			{
				Append("  Ключ CurseForge сохранён - моды будут сверяться и там\n", C.Green);
			}
		}
		finally
		{
			if (dlg != null)
			{
				((IDisposable)dlg).Dispose();
			}
		}
	}

	private static bool ShouldSkipLauncherInfraJar(string fullPath)
	{
		if (string.IsNullOrEmpty(fullPath))
		{
			return false;
		}
		string text = fullPath.Replace('/', '\\');
		if (text.Contains("\\ichor\\", StringComparison.OrdinalIgnoreCase) || text.Contains("\\.ichor\\", StringComparison.OrdinalIgnoreCase) || text.Contains("ichormodule-libs", StringComparison.OrdinalIgnoreCase))
		{
			return true;
		}
		string fileName = Path.GetFileName(fullPath);
		if (Regex.IsMatch(fileName, "^temp\\d+\\.jar$", RegexOptions.IgnoreCase))
		{
			return true;
		}
		if (fileName.StartsWith("net_fabricmc_fabric_loader_", StringComparison.OrdinalIgnoreCase) && fileName.Contains("-lunar", StringComparison.OrdinalIgnoreCase) && text.Contains("lunar", StringComparison.OrdinalIgnoreCase))
		{
			return true;
		}
		return false;
	}

	private static bool ShouldSkipDir(string dirPath)
	{
		string low = dirPath.ToLowerInvariant();
		if (low.Contains("\\ichor\\") || low.Contains("ichormodule-libs"))
		{
			return true;
		}
		if (LauncherMarkers.Any((string m) => low.Contains(m)))
		{
			return false;
		}
		string value = Environment.GetFolderPath(Environment.SpecialFolder.Windows).ToLowerInvariant();
		string value2 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles).ToLowerInvariant();
		string value3 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86).ToLowerInvariant();
		if (low.StartsWith(value))
		{
			return true;
		}
		if (low.StartsWith(value2))
		{
			return true;
		}
		if (low.StartsWith(value3))
		{
			return true;
		}
		if (Regex.IsMatch(low, "\\\\users\\\\[^\\\\]+\\\\.gradle\\\\"))
		{
			return true;
		}
		if (Regex.IsMatch(low, "\\\\users\\\\[^\\\\]+\\\\.m2\\\\"))
		{
			return true;
		}
		if (Regex.IsMatch(low, "\\\\users\\\\[^\\\\]+\\\\.android\\\\"))
		{
			return true;
		}
		if (Regex.IsMatch(low, "\\\\users\\\\[^\\\\]+\\\\appdata\\\\local\\\\jetbrains\\\\"))
		{
			return true;
		}
		if (Regex.IsMatch(low, "\\\\users\\\\[^\\\\]+\\\\appdata\\\\local\\\\android\\\\"))
		{
			return true;
		}
		if (Regex.IsMatch(low, "\\\\users\\\\[^\\\\]+\\\\appdata\\\\local\\\\temp\\\\"))
		{
			return true;
		}
		string value4 = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData).ToLowerInvariant();
		string value5 = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData).ToLowerInvariant();
		if ((low.StartsWith(value4) || low.StartsWith(value5)) && new string[9] { "\\jdk\\", "\\jre\\", "\\java\\", "\\gradle\\", "\\maven\\", "\\nodejs\\", "\\npm\\", "\\eclipse\\", "\\intellij idea\\" }.Any((string s) => low.Contains(s)))
		{
			return true;
		}
		if (new string[12]
		{
			"\\screenshots\\", "\\logs\\", "\\crash-reports\\", "\\backups\\", "\\saves\\", "\\schematics\\", "\\assets\\", "\\datapacks\\", "\\remap\\", "\\dependencies\\",
			"\\natives\\", "\\meta\\libraries\\"
		}.Any((string s) => low.Contains(s) || low.EndsWith(s.TrimEnd('\\'))))
		{
			return true;
		}
		if (low.Contains("\\runtime\\") && (low.Contains("\\runtime\\bin\\") || low.Contains("\\runtime\\lib\\")))
		{
			return true;
		}
		return false;
	}

	private static LibraryScanMode GetLibraryScanMode(string filePath, long fileSize)
	{
		string text = filePath.ToLowerInvariant();
		string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(text);
		if (fileNameWithoutExtension.Contains("-natives-"))
		{
			if (fileSize <= 5000000)
			{
				return LibraryScanMode.Skip;
			}
			return LibraryScanMode.Full;
		}
		Match match = Regex.Match(fileNameWithoutExtension, "^(.*?)-\\d+\\.");
		string key = ((match != null && match.Success) ? match.Groups[1].Value : fileNameWithoutExtension);
		if (_librarySizeRanges.TryGetValue(key, out (long, long) value))
		{
			if (fileSize >= value.Item1 && fileSize <= value.Item2)
			{
				return LibraryScanMode.Skip;
			}
			return LibraryScanMode.Full;
		}
		if (!IsUnknownLibrarySuspicious(text, fileSize))
		{
			return LibraryScanMode.BannedClassOnly;
		}
		return LibraryScanMode.Full;
	}

	private static bool IsUnknownLibrarySuspicious(string pathLow, long size)
	{
		if (size > _unknownLibMaxSize)
		{
			return true;
		}
		int num = pathLow.LastIndexOf("\\libraries\\");
		if (num < 0)
		{
			return false;
		}
		int num2 = num + 11;
		string afterLib = pathLow.Substring(num2, pathLow.Length - num2);
		if (afterLib.Count((char c) => c == '\\') < 3)
		{
			return true;
		}
		if (_controlledNamespaces.Any((string ns) => afterLib.Contains(ns)))
		{
			return true;
		}
		return false;
	}

	private static string DriveList()
	{
		List<string> list = new List<string>();
		DriveInfo[] drives = DriveInfo.GetDrives();
		foreach (DriveInfo driveInfo in drives)
		{
			try
			{
				if ((driveInfo.DriveType == DriveType.Fixed || driveInfo.DriveType == DriveType.Removable) && driveInfo.IsReady)
				{
					list.Add(driveInfo.Name.TrimEnd('\\'));
				}
			}
			catch
			{
			}
		}
		if (list.Count <= 0)
		{
			return "не найдено";
		}
		return string.Join(", ", list);
	}

	private static bool ZipContainsJavaCode(string zipPath)
	{
		try
		{
			using ZipArchive zipArchive = ZipFile.OpenRead(zipPath);
			foreach (ZipArchiveEntry entry in zipArchive.Entries)
			{
				string text = entry.FullName.ToLowerInvariant();
				if (text.EndsWith(".class"))
				{
					return true;
				}
				bool flag;
				switch (text)
				{
				case "fabric.mod.json":
				case "mods.toml":
				case "mcmod.info":
				case "quilt.mod.json":
				case "neoforge.mods.toml":
					flag = true;
					break;
				default:
					flag = false;
					break;
				}
				if (flag)
				{
					return true;
				}
			}
		}
		catch
		{
		}
		return false;
	}

	private static string Sha1(string path)
	{
		using SHA1 sHA = SHA1.Create();
		using FileStream inputStream = File.OpenRead(path);
		return Convert.ToHexString(sHA.ComputeHash(inputStream)).ToLowerInvariant();
	}

	private static void LoadVerifiedCache()
	{
		try
		{
			if (!File.Exists(CachePath))
			{
				return;
			}
			JsonDocument jsonDocument = JsonDocument.Parse(File.ReadAllText(CachePath));
			Dictionary<string, VerifiedCacheEntry> dictionary = new Dictionary<string, VerifiedCacheEntry>(StringComparer.OrdinalIgnoreCase);
			foreach (JsonProperty item in jsonDocument.RootElement.EnumerateObject())
			{
				dictionary[item.Name.ToLowerInvariant()] = new VerifiedCacheEntry
				{
					Title = ((item.Value.TryGetProperty("title", out var value) && value.ValueKind == JsonValueKind.String) ? value.GetString() : null),
					Source = (item.Value.TryGetProperty("source", out var value2) ? (value2.GetString() ?? "") : ""),
					UtcTicks = ((item.Value.TryGetProperty("utc", out var value3) && value3.TryGetInt64(out var value4)) ? value4 : 0)
				};
			}
			lock (CacheLock)
			{
				VerifiedCache = dictionary;
			}
		}
		catch
		{
		}
	}

	private static void SaveVerifiedCache()
	{
		try
		{
			Dictionary<string, VerifiedCacheEntry> dictionary;
			lock (CacheLock)
			{
				dictionary = new Dictionary<string, VerifiedCacheEntry>(VerifiedCache, StringComparer.OrdinalIgnoreCase);
			}
			if (dictionary.Count == 0)
			{
				return;
			}
			using MemoryStream memoryStream = new MemoryStream();
			using (Utf8JsonWriter utf8JsonWriter = new Utf8JsonWriter(memoryStream, new JsonWriterOptions
			{
				Indented = false
			}))
			{
				utf8JsonWriter.WriteStartObject();
				foreach (KeyValuePair<string, VerifiedCacheEntry> item in dictionary)
				{
					utf8JsonWriter.WritePropertyName(item.Key);
					utf8JsonWriter.WriteStartObject();
					if (item.Value.Title != null)
					{
						utf8JsonWriter.WriteString("title", item.Value.Title);
					}
					else
					{
						utf8JsonWriter.WriteNull("title");
					}
					utf8JsonWriter.WriteString("source", item.Value.Source);
					utf8JsonWriter.WriteNumber("utc", item.Value.UtcTicks);
					utf8JsonWriter.WriteEndObject();
				}
				utf8JsonWriter.WriteEndObject();
			}
			File.WriteAllBytes(CachePath, memoryStream.ToArray());
		}
		catch
		{
		}
	}

	private static void PutCache(string hash, string? title, string source)
	{
		hash = hash.ToLowerInvariant();
		lock (CacheLock)
		{
			VerifiedCache[hash] = new VerifiedCacheEntry
			{
				Title = title,
				Source = source,
				UtcTicks = DateTime.UtcNow.Ticks
			};
		}
	}

	private static bool TryGetFreshCache(string hash, out VerifiedCacheEntry? entry)
	{
		entry = null;
		hash = hash.ToLowerInvariant();
		lock (CacheLock)
		{
			if (!VerifiedCache.TryGetValue(hash, out VerifiedCacheEntry value))
			{
				return false;
			}
			entry = value;
		}
		TimeSpan timeSpan = TimeSpan.FromTicks(Math.Max(0L, DateTime.UtcNow.Ticks - entry.UtcTicks));
		if (entry.Title == null)
		{
			return timeSpan <= MissTtl;
		}
		return timeSpan <= HitTtl;
	}

	private static bool IsNeverReportHit(string hit)
	{
		if (string.IsNullOrWhiteSpace(hit))
		{
			return true;
		}
		if (NeverReportHits.Any((string n) => hit.Equals(n, StringComparison.OrdinalIgnoreCase)))
		{
			return true;
		}
		string text = hit.Trim().ToLowerInvariant();
		if (text.Contains("inertia"))
		{
			return true;
		}
		if (text.Contains("selfdestruct") || text.Contains("self_destruct") || text.Contains("self-destruct"))
		{
			return true;
		}
		if (text.Contains("undetect"))
		{
			return true;
		}
		bool flag;
		switch (text)
		{
		case "catalyst":
		case "catalyst/":
		case "catalyst\\":
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (flag)
		{
			return true;
		}
		if (text.Contains("sculk_catalyst") || text.Contains("sculk-catalyst"))
		{
			return true;
		}
		return false;
	}

	private static bool IsFreeCamHit(string hit)
	{
		return hit.Replace('\\', '/').Contains("freecam", StringComparison.OrdinalIgnoreCase);
	}

	private static bool IsLegitJumpResetHit(string content)
	{
		return JumpResetLegitMarkers.Any((string m) => content.Contains(m, StringComparison.OrdinalIgnoreCase));
	}

	private static bool IsLegitVoiceChatMod(string jarPath)
	{
		try
		{
			using ZipArchive zipArchive = ZipFile.OpenRead(jarPath);
			ZipArchiveEntry zipArchiveEntry = zipArchive.GetEntry("fabric.mod.json") ?? zipArchive.GetEntry("quilt.mod.json");
			if (zipArchiveEntry != null)
			{
				using Stream stream = zipArchiveEntry.Open();
				using StreamReader streamReader = new StreamReader(stream, Encoding.UTF8);
				string text = streamReader.ReadToEnd();
				if (Regex.IsMatch(text, "\"id\"\\s*:\\s*\"(plasmo[-_]?voice|voicechat)\"", RegexOptions.IgnoreCase))
				{
					return true;
				}
				if (text.Contains("su.plo.voice", StringComparison.OrdinalIgnoreCase))
				{
					return true;
				}
				if (text.Contains("de.maxhenkel.voicechat", StringComparison.OrdinalIgnoreCase))
				{
					return true;
				}
			}
			ZipArchiveEntry zipArchiveEntry2 = zipArchive.GetEntry("META-INF/mods.toml") ?? zipArchive.GetEntry("mods.toml");
			if (zipArchiveEntry2 != null)
			{
				using Stream stream2 = zipArchiveEntry2.Open();
				using StreamReader streamReader2 = new StreamReader(stream2, Encoding.UTF8);
				string text2 = streamReader2.ReadToEnd();
				if (text2.Contains("modId=\"voicechat\"", StringComparison.OrdinalIgnoreCase) || text2.Contains("modId=\"plasmo-voice\"", StringComparison.OrdinalIgnoreCase) || text2.Contains("modId=\"plasmovoice\"", StringComparison.OrdinalIgnoreCase) || text2.Contains("de.maxhenkel.voicechat", StringComparison.OrdinalIgnoreCase))
				{
					return true;
				}
			}
			foreach (ZipArchiveEntry entry in zipArchive.Entries)
			{
				string text3 = entry.FullName.Replace('\\', '/');
				if (text3.StartsWith("su/plo/voice/", StringComparison.OrdinalIgnoreCase))
				{
					return true;
				}
				if (text3.StartsWith("de/maxhenkel/voicechat/", StringComparison.OrdinalIgnoreCase))
				{
					return true;
				}
			}
		}
		catch
		{
		}
		return false;
	}

	private static bool IsDawnOrFeatherClient(string jarPath)
	{
		string text = Path.GetFileName(jarPath).ToLowerInvariant();
		if (text.Contains("feather-fabric") || text.StartsWith("feather-") || text.Contains("dawn-client"))
		{
			return true;
		}
		try
		{
			using ZipArchive zipArchive = ZipFile.OpenRead(jarPath);
			foreach (ZipArchiveEntry entry in zipArchive.Entries)
			{
				string text2 = entry.FullName.Replace('\\', '/');
				if (text2.StartsWith("gg/dawn/", StringComparison.OrdinalIgnoreCase))
				{
					return true;
				}
				if (text2.StartsWith("net/digitalingot/", StringComparison.OrdinalIgnoreCase))
				{
					return true;
				}
				if (text2.Contains("feather/modulename", StringComparison.OrdinalIgnoreCase))
				{
					return true;
				}
			}
		}
		catch
		{
		}
		return false;
	}

	private static List<string> FilterHits(List<string> found, string path)
	{
		if (found == null || found.Count == 0)
		{
			return found ?? new List<string>();
		}
		bool flag = found.Any(IsFreeCamHit) && IsLegitVoiceChatMod(path);
		bool flag2 = found.Any((string text) => text.Equals("JumpReset", StringComparison.OrdinalIgnoreCase)) && IsDawnOrFeatherClient(path);
		List<string> list = new List<string>();
		foreach (string h in found)
		{
			if (!IsNeverReportHit(h) && (!flag || !IsFreeCamHit(h)) && (!flag2 || !h.Equals("JumpReset", StringComparison.OrdinalIgnoreCase)) && !list.Any((string x) => x.Equals(h, StringComparison.OrdinalIgnoreCase)))
			{
				list.Add(h);
			}
		}
		return list;
	}

	private static string? FindClassPathInZipArchive(ZipArchive zip, string[] classPaths)
	{
		string text = string.Join("\n", zip.Entries.Select((ZipArchiveEntry e) => e.FullName.ToLowerInvariant()));
		foreach (string text2 in classPaths)
		{
			if (text.Contains(text2.ToLower()) && !IsNeverReportHit(text2))
			{
				return text2;
			}
		}
		return null;
	}

	private static bool TryScanNestedJars(FileInfo parent, out Findings findings, out bool blocked, CancellationToken token)
	{
		findings = null;
		blocked = false;
		try
		{
			using ZipArchive zipArchive = ZipFile.OpenRead(parent.FullName);
			foreach (ZipArchiveEntry entry in zipArchive.Entries)
			{
				token.ThrowIfCancellationRequested();
				if (string.IsNullOrEmpty(entry.Name) || !entry.FullName.Replace('\\', '/').Contains("META-INF/jars/", StringComparison.OrdinalIgnoreCase) || !entry.Name.EndsWith(".jar", StringComparison.OrdinalIgnoreCase))
				{
					continue;
				}
				if (entry.Length > 64 * 1024 * 1024) throw new InvalidDataException("Слишком большой вложенный архив");
				using MemoryStream memoryStream = new MemoryStream();
				using (Stream stream = entry.Open())
				{
					stream.CopyTo(memoryStream);
				}
				if (memoryStream.Length == 0L)
				{
					continue;
				}
				memoryStream.Position = 0L;
				using ZipArchive zip = new ZipArchive(memoryStream, ZipArchiveMode.Read, leaveOpen: false);
				if (ReadModInfo(zip).ServerOnly) continue;
				var nested = new Findings(parent, entry.FullName);
				string cheat = FindClassPathInZipArchive(zip, CheatClassPaths);
				string banned = FindClassPathInZipArchive(zip, BannedClassPaths);
				AddHint(nested.Hints, cheat);
				AddHint(nested.Hints, banned);
				nested.LinkPaths(zip);
				var matches = ReadSignatures(zip, null, token, nested);
				foreach (string hit in matches) AddHint(nested.Hints, hit);
				if (nested.Hints.Count == 0) continue;
				blocked = cheat == null && !matches.Any(ModuleRules.IsCheatModule) && !matches.Any(MacroRules.IsRule)
					&& (banned != null || matches.All(IsBlockedHit));
				findings = nested;
				return true;
			}
		}
		catch (NotSupportedException ex)
		{
			throw new InvalidDataException("Ошибка чтения вложенного архива", ex);
		}
		return false;
	}

	private static string? ZoneId(string path)
	{
		try
		{
			Match match = Regex.Match(File.ReadAllText(path + ":Zone.Identifier"), "HostUrl=(.+)");
			return match.Success ? match.Groups[1].Value.Trim() : null;
		}
		catch
		{
			return null;
		}
	}

	private void PopulateResults(List<(string N, string FullPath, string? Zone)> verified, List<(string F, string P, string? Z)> unknown, List<Findings> cheats, List<Findings> banned, List<Findings> processed)
	{
		_resultSections.Clear();
		AddSection("cheats", $"Сигнатуры ({cheats.Count})", C.Red, cheats.Select(m => MatchRow(m, "✗", C.Red)));
		AddSection("blocked", $"Запрещены ({banned.Count})", C.Blocked, banned.Select(m => MatchRow(m, "⊘", C.Blocked)));
		AddSection("verified", $"Известные ({verified.Count})", C.Green, verified.Select<(string, string, string), ResultRow>(((string N, string FullPath, string Zone) m) => new ResultRow
		{
			Cols = new string[5]
			{
				"✓  " + m.N,
				Path.GetDirectoryName(m.FullPath) ?? "",
				(m.Zone != null) ? SourceLabel(m.Zone) : "-",
				FmtSize(m.FullPath),
				"Известные" + RemapNote(m.FullPath) + LoadedNote(m.FullPath)
			},
			Accent = C.Green,
			Details = C.Green,
			FullPath = m.FullPath,
			SizeBytes = SizeBytesOf(m.FullPath)
		}));
		AddSection("unknown", $"Неизвестны ({unknown.Count})", C.Orange, unknown.Select<(string, string, string), ResultRow>(((string F, string P, string Z) m) => new ResultRow
		{
			Cols = new string[5]
			{
				"?  " + m.F,
				Path.GetDirectoryName(m.P) ?? "",
				(m.Z != null) ? SourceLabel(m.Z) : "-",
				FmtSize(m.P),
				(_unreadable.ContainsKey(m.P) ? "Не удалось прочитать архив" : _lastOffline ? "Локальная проверка" :
					_dbFailed.ContainsKey(m.P) ? "Не все базы ответили" : "Нет в базах") + RemapNote(m.P) + LoadedNote(m.P)
			},
			Accent = C.Orange,
			Details = C.Orange,
			FullPath = m.P,
			SizeBytes = SizeBytesOf(m.P)
		}));
		AddSection("processed", $"Копии лаунчера ({processed.Count})", C.Soft, processed.Select(m => MatchRow(m, "•", C.Soft, true)));

		ResultRow MatchRow(Findings m, string symbol, Color color, bool copy = false)
		{
			string path = m.File.FullName;
			string source = copy ? (_loadedJars.Contains(path) ? "загружен" : "копия")
				: ZoneId(path) is string zone ? SourceLabel(zone) : "-";
			string details = FormatHints(m.Hints);
			if (m.FileReason != null) details += " — " + m.FileReason;
			if (copy)
				details = $"мод: {GuessProcessedSource(m.File.Name)}  ·  " + (m.Hints.Count == 0 ? "Совпадений нет" : details);
			else
				details += RemapNote(path) + LoadedNote(path);
			return new ResultRow
			{
				Cols = [$"{symbol}  {m.DisplayName}", m.File.DirectoryName ?? "", source, FmtSize(path), details],
				Accent = color,
				Details = copy && m.Hints.Count > 0 ? C.Red : color,
				FullPath = path,
				Matches = m.Hints.Count > 0 ? m : null,
				SizeBytes = SizeBytesOf(path)
			};
		}
		ApplySort();
		RefreshResultList();
		void AddSection(string id, string title, Color color, IEnumerable<ResultRow> rows)
		{
			List<ResultRow> list = rows.ToList();
			if (list.Count != 0)
			{
				_resultSections.Add(new ResultSection
				{
					Id = id,
					Title = title,
					Color = color,
					Collapsed = id is "verified" or "unknown" or "processed",
					Rows = list
				});
			}
		}
		static string FmtSize(string path)
		{
			try
			{
				long bytes = new FileInfo(path).Length;
				return bytes < 1024 ? $"{bytes} Б" : bytes < 1048576 ? $"{bytes / 1024.0:0.#} КБ" : $"{bytes / 1048576.0:0.#} МБ";
			}
			catch
			{
				return "-";
			}
		}
		static long SizeBytesOf(string path)
		{
			try
			{
				return new FileInfo(path).Length;
			}
			catch
			{
				return 0L;
			}
		}
	}

	private static string CleanName(string s)
	{
		int i;
		for (i = 0; i < s.Length && !char.IsLetterOrDigit(s[i]); i++)
		{
		}
		int num = i;
		return s.Substring(num, s.Length - num);
	}

	private void SortByColumn(int col)
	{
		if (col >= 0 && col <= 4)
		{
			if (_sortCol == col)
			{
				_sortAsc = !_sortAsc;
			}
			else
			{
				_sortCol = col;
				_sortAsc = true;
			}
			ApplySort();
			RefreshResultList();
		}
	}

	private void SortSet(int col, bool asc)
	{
		_sortCol = col;
		_sortAsc = asc;
		ApplySort();
		RefreshResultList();
	}

	private void ApplySort()
	{
		if (_sortCol < 0)
		{
			return;
		}
		foreach (ResultSection resultSection in _resultSections)
		{
			Comparison<ResultRow> cmp = ((_sortCol == 3) ? ((Comparison<ResultRow>)((ResultRow a, ResultRow b) => a.SizeBytes.CompareTo(b.SizeBytes))) : ((Comparison<ResultRow>)((ResultRow a, ResultRow b) => string.Compare(CleanName(a.Cols[_sortCol]), CleanName(b.Cols[_sortCol]), StringComparison.OrdinalIgnoreCase))));
			resultSection.Rows.Sort((ResultRow a, ResultRow b) => (!_sortAsc) ? (-cmp(a, b)) : cmp(a, b));
		}
	}

	private void SaveReport()
	{
		if (base.InvokeRequired)
		{
			Invoke(SaveReport);
			return;
		}
		try
		{
			using var picker = new FolderBrowserDialog { Description = "Где сохранить отчёт R-check?", UseDescriptionForTitle = true };
			if (picker.ShowDialog(this) != DialogResult.OK) return;
			string text = Path.Combine(picker.SelectedPath, $"R-check {DateTime.Now:yyyy-MM-dd HH-mm-ss}");
			Directory.CreateDirectory(text);
			int num = 0;
			num += WriteSectionFile(Path.Combine(text, "cheats.txt"), "cheats");
			num += WriteSectionFile(Path.Combine(text, "blocked.txt"), "blocked");
			num += WriteSectionFile(Path.Combine(text, "unknown.txt"), "unknown");
			num += WriteSectionFile(Path.Combine(text, "verified.txt"), "verified");
			num += WriteSectionFile(Path.Combine(text, "processed.txt"), "processed");
			MessageBox.Show($"Сохранено записей: {num}\n{text}", "Отчёт R-check", MessageBoxButtons.OK, MessageBoxIcon.Asterisk);
			try
			{
				Process.Start("explorer.exe", text);
			}
			catch
			{
			}
		}
		catch (Exception ex)
		{
			MessageBox.Show("Ошибка сохранения:\n" + ex.Message, "Save", MessageBoxButtons.OK, MessageBoxIcon.Hand);
		}
	}

	private int WriteSectionFile(string file, string sectionId)
	{
		ResultSection resultSection = _resultSections.FirstOrDefault((ResultSection s) => s.Id == sectionId);
		StringBuilder stringBuilder = new StringBuilder();
		int num = 0;
		if (resultSection != null)
		{
			foreach (ResultRow row in resultSection.Rows)
			{
				string value = CleanName(row.Cols[0]).Trim();
				string value2 = ((row.Cols.Length > 1) ? row.Cols[1] : "").Trim();
				string value3 = ((row.Cols.Length > 2) ? row.Cols[2] : "").Trim();
				string value4 = ((row.Cols.Length > 3) ? row.Cols[3] : "").Trim();
				string value5 = ((row.Cols.Length > 4) ? row.Cols[4] : "").Trim();
				StringBuilder stringBuilder2 = stringBuilder;
				StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(12, 5, stringBuilder2);
				handler.AppendFormatted(value);
				handler.AppendLiteral(" | ");
				handler.AppendFormatted(value2);
				handler.AppendLiteral(" | ");
				handler.AppendFormatted(value3);
				handler.AppendLiteral(" | ");
				handler.AppendFormatted(value4);
				handler.AppendLiteral(" | ");
				handler.AppendFormatted(value5);
				stringBuilder2.AppendLine(ref handler);
				num++;
			}
		}
		File.WriteAllText(file, stringBuilder.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
		return num;
	}

	private void RefreshResultList()
	{
		if (base.InvokeRequired)
		{
			Invoke(RefreshResultList);
			return;
		}
		var query = _search.Box.Text.Trim();
		_resultsLv.BeginUpdate();
		_resultsLv.Items.Clear();
		foreach (ResultSection resultSection in _resultSections)
		{
			if (_category != null && resultSection.Id != _category) continue;
			var rows = query.Length == 0 ? resultSection.Rows :
				resultSection.Rows.Where(r => r.Cols.Any(c => c.Contains(query, StringComparison.OrdinalIgnoreCase))
					|| r.FullPath.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();
			resultSection.VisibleCount = rows.Count;
			if (rows.Count == 0) continue;
			ListViewItem listViewItem = new ListViewItem("")
			{
				Tag = "hdr:" + resultSection.Id
			};
			for (int i = 0; i < 4; i++)
			{
				listViewItem.SubItems.Add("");
			}
			_resultsLv.Items.Add(listViewItem);
			if (resultSection.Collapsed)
			{
				continue;
			}
			foreach (ResultRow row in rows)
			{
				ListViewItem listViewItem2 = new ListViewItem(row.Cols)
				{
					Tag = row,
					UseItemStyleForSubItems = false
				};
				listViewItem2.SubItems[0].ForeColor = row.Accent;
				listViewItem2.SubItems[1].ForeColor = C.T2;
				listViewItem2.SubItems[2].ForeColor = C.T2;
				listViewItem2.SubItems[3].ForeColor = C.T2;
				listViewItem2.SubItems[4].ForeColor = row.Details;
				_resultsLv.Items.Add(listViewItem2);
			}
		}
		_resultsLv.EndUpdate();
		_resultsLv.Visible = _resultsLv.Items.Count != 0;
		_emptyHint.Visible = _resultsLv.Items.Count == 0;
		if (_resultSections.Count > 0 && _resultsLv.Items.Count == 0)
			ShowHint("Совпадений нет", "Нажмите Esc, чтобы сбросить фильтры");
	}

	private static string FindJarPath(string fileName)
	{
		return fileName;
	}

	private static bool ContainsBytes(byte[] data, byte[] pattern)
	{
		int num = data.Length - pattern.Length;
		for (int i = 0; i <= num; i++)
		{
			bool flag = true;
			for (int j = 0; j < pattern.Length; j++)
			{
				if (data[i + j] != pattern[j])
				{
					flag = false;
					break;
				}
			}
			if (flag)
			{
				return true;
			}
		}
		return false;
	}

	private static (bool found, List<string> classes) CheckObfuscatedClasses(string path, Findings? findings = null)
	{
		List<string> list = new List<string>();
		try
		{
			using ZipArchive zipArchive = ZipFile.OpenRead(path);
			List<ZipArchiveEntry> list2 = zipArchive.Entries.Where((ZipArchiveEntry e) => e.FullName.EndsWith(".class")).ToList();
			if (list2.Count == 0 || list2.Count > 30)
			{
				return (found: false, classes: list);
			}
			List<byte> list3 = new List<byte>();
			int num = 0;
			foreach (ZipArchiveEntry item in list2)
			{
				string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(item.Name);
				if (fileNameWithoutExtension.Length == 1 && char.IsLetter(fileNameWithoutExtension[0]))
				{
					num++;
				}
				try
				{
					using Stream stream = item.Open();
					using MemoryStream memoryStream = new MemoryStream();
					stream.CopyTo(memoryStream);
					var classData = memoryStream.ToArray();
					list3.AddRange(classData);
					if (findings != null && DoomsdayPatterns.Any(pattern => classData.AsSpan().IndexOf(pattern) >= 0))
						findings.Link(ObfDummyLabel, item.FullName);
				}
				catch
				{
				}
			}
			byte[] data = list3.ToArray();
			byte[][] doomsdayPatterns = DoomsdayPatterns;
			foreach (byte[] pattern in doomsdayPatterns)
			{
				if (ContainsBytes(data, pattern))
				{
					list.Add("Doomsday");
					return (found: true, classes: list);
				}
			}
			string text = string.Join("\n", list2.Select((ZipArchiveEntry e) => e.FullName));
			string[] doomsdayClassNames = DoomsdayClassNames;
			foreach (string text2 in doomsdayClassNames)
			{
				if (text.Contains(text2, StringComparison.OrdinalIgnoreCase))
				{
					list.Add("Doomsday (" + text2 + ")");
					foreach (var entry in list2.Where(e => e.FullName.Contains(text2, StringComparison.OrdinalIgnoreCase)))
						findings?.Link(ObfDummyLabel, entry.FullName);
					return (found: true, classes: list);
				}
			}
			if (num >= 5)
			{
				foreach (var entry in list2.Where(e => Path.GetFileNameWithoutExtension(e.Name) is { Length: 1 } name && char.IsLetter(name[0])))
					findings?.Link(ObfDummyLabel, entry.FullName);
				list.Add("Doomsday");
				return (found: true, classes: list);
			}
		}
		catch
		{
		}
		return (found: false, classes: list);
	}

	private static string? FindClassPath(string path, string[] classPaths)
	{
		try
		{
			using ZipArchive zipArchive = ZipFile.OpenRead(path);
			string text = string.Join("\n", zipArchive.Entries.Select((ZipArchiveEntry e) => e.FullName.ToLower()));
			foreach (string text2 in classPaths)
			{
				if (text.Contains(text2.ToLower()) && !IsNeverReportHit(text2) && (!IsFreeCamHit(text2) || !IsLegitVoiceChatMod(path)))
				{
					return text2;
				}
			}
		}
		catch
		{
		}
		return null;
	}

	private static string? FindBannedClass(string path, string[] bannedPaths)
	{
		return FindClassPath(path, bannedPaths);
	}

	private static bool IsBvCheatFileName(string fileName)
	{
		string fileName2 = Path.GetFileName(fileName);
		if (!fileName2.EndsWith(".jar", StringComparison.OrdinalIgnoreCase))
		{
			return false;
		}
		if (fileName2.Contains("friends", StringComparison.OrdinalIgnoreCase))
		{
			return false;
		}
		if (fileName2.Length >= 2 && fileName2[0] == 'B')
		{
			return fileName2[1] == 'V';
		}
		return false;
	}

	private static void AddHint(List<string> hints, string? value)
	{
		if (!string.IsNullOrEmpty(value) && !hints.Any((string h) => h.Equals(value, StringComparison.OrdinalIgnoreCase)))
		{
			hints.Add(value);
		}
	}

	private static void AddObfDummyHint(List<string> hints)
	{
		AddHint(hints, "Doomsday");
	}

	private static string FormatHints(List<string>? hints)
	{
		if (hints == null || hints.Count == 0)
		{
			return "";
		}
		List<string> list = new List<string>();
		var modules = hints.Where(ModuleRules.IsModule).Select(Findings.Token).ToArray();
		if (modules.Length > 0)
			list.Add(modules.Length == 1 ? "Модуль: " + modules[0] : $"Модули ({modules.Length}): " + string.Join(", ", modules));
		foreach (string hint in hints)
		{
			string text = (hint ?? "").Trim();
			if (text.Length == 0 || ModuleRules.IsModule(text))
			{
				continue;
			}
			if (MacroRules.IsRule(text) || text.StartsWith("AutoClicker · ", StringComparison.Ordinal))
			{
				list.Add(text);
			}
			else if (text.Contains('/') || text.Contains('\\'))
			{
				string text2 = text.Replace('\\', '/').TrimEnd('/');
				int num = text2.LastIndexOf('/');
				if (num >= 0 && num < text2.Length - 1)
				{
					string text3 = text2;
					int num2 = num + 1;
					text2 = text3.Substring(num2, text3.Length - num2);
				}
				list.Add(text2 + " (класс)");
			}
			else
			{
				list.Add(text + " (строка)");
			}
		}
		return string.Join(", ", list);
	}

	private static List<string> FindClassesByToken(string path, string token, int max = 4)
	{
		List<string> list = new List<string>();
		if (string.IsNullOrWhiteSpace(token))
		{
			return list;
		}
		string text = token.Trim().Replace('\\', '/').TrimEnd('/')
			.ToLowerInvariant();
		if (text.Length < 3 || IsNeverReportHit(text))
		{
			return list;
		}
		try
		{
			using ZipArchive zipArchive = ZipFile.OpenRead(path);
			foreach (ZipArchiveEntry entry in zipArchive.Entries)
			{
				if (!entry.FullName.EndsWith(".class", StringComparison.OrdinalIgnoreCase))
				{
					continue;
				}
				string text2 = entry.FullName.Replace('\\', '/');
				if (text2.ToLowerInvariant().Contains(text) && (!IsFreeCamHit(text) || !IsLegitVoiceChatMod(path)))
				{
					string text3 = text2;
					string text4 = text3.Substring(0, text3.Length - 6);
					if (!list.Contains<string>(text4, StringComparer.OrdinalIgnoreCase))
					{
						list.Add(text4);
					}
					if (list.Count >= max)
					{
						break;
					}
				}
			}
		}
		catch
		{
		}
		return list;
	}

	private static bool EntryMatchesClassPath(string entryFullName, string classPath)
	{
		string text = entryFullName.Replace('\\', '/');
		string text2 = classPath.Replace('\\', '/').Replace('.', '/');
		if (!text2.EndsWith(".class", StringComparison.OrdinalIgnoreCase))
		{
			text2 += ".class";
		}
		return text.Contains(text2, StringComparison.OrdinalIgnoreCase);
	}

	private static void AddSuspicious(Dictionary<string, string> map, string entryPath, string reason)
	{
		if (map.TryGetValue(entryPath, out string value))
		{
			if (!value.Contains(reason, StringComparison.OrdinalIgnoreCase))
			{
				map[entryPath] = value + "; " + reason;
			}
		}
		else
		{
			map[entryPath] = reason;
		}
	}

	private static string ShortSuspiciousLabel(string reason)
	{
		string text = reason;
		if (text.StartsWith("cheat str:", StringComparison.OrdinalIgnoreCase))
		{
			string text2 = text;
			text = text2.Substring(10, text2.Length - 10).Trim();
		}
		else if (text.StartsWith("banned str:", StringComparison.OrdinalIgnoreCase))
		{
			string text2 = text;
			text = text2.Substring(11, text2.Length - 11).Trim();
		}
		else if (text.Equals("cheat class", StringComparison.OrdinalIgnoreCase))
		{
			text = "cheat class";
		}
		else if (text.Equals("banned class", StringComparison.OrdinalIgnoreCase))
		{
			text = "banned class";
		}
		else if (text.Equals("obfuscated", StringComparison.OrdinalIgnoreCase))
		{
			text = "Doomsday";
		}
		if (text.Length <= 28)
		{
			return text;
		}
		return text.Substring(0, 25) + "...";
	}

	private static string CleanNodeLabel(string text)
	{
		int num = text.IndexOf("  ⚠", StringComparison.Ordinal);
		if (num < 0)
		{
			return text;
		}
		return text.Substring(0, num);
	}

	private static Dictionary<string, string> CollectSuspiciousClassMatches(string jarPath)
	{
		Dictionary<string, string> dictionary = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		try
		{
			using ZipArchive zipArchive = ZipFile.OpenRead(jarPath);
			if (ReadModInfo(zipArchive).ServerOnly) return dictionary;
			List<ZipArchiveEntry> list = zipArchive.Entries.Where((ZipArchiveEntry e) => e.FullName.EndsWith(".class", StringComparison.OrdinalIgnoreCase)).ToList();
			foreach (ZipArchiveEntry item2 in list)
			{
				string[] cheatClassPaths = CheatClassPaths;
				foreach (string classPath in cheatClassPaths)
				{
					if (EntryMatchesClassPath(item2.FullName, classPath))
					{
						AddSuspicious(dictionary, item2.FullName, "cheat class");
					}
				}
				cheatClassPaths = BannedClassPaths;
				foreach (string classPath2 in cheatClassPaths)
				{
					if (EntryMatchesClassPath(item2.FullName, classPath2))
					{
						AddSuspicious(dictionary, item2.FullName, "banned class");
					}
				}
			}
			List<string> item = CheckObfuscatedClasses(jarPath).classes;
			if (item.Count > 0)
			{
				foreach (string item3 in item)
				{
					AddSuspicious(dictionary, item3, "Doomsday");
				}
			}
			var strings = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			foreach (ZipArchiveEntry item4 in list)
			{
				try
				{
					using Stream stream = item4.Open();
					using MemoryStream memoryStream = new MemoryStream();
					stream.CopyTo(memoryStream);
					var rules = MatchClass(item4.Name, memoryStream.GetBuffer().AsSpan(0, (int)memoryStream.Length), strings);
					if (rules != null)
						foreach (var rule in rules) AddSuspicious(dictionary, item4.FullName, rule.Label);
					ModuleRules.RemoveDuplicateStrings(strings);
					foreach (string hit in strings.OrderByDescending(ModuleRules.IsModule))
						AddSuspicious(dictionary, item4.FullName, ModuleRules.IsModule(hit) ? hit :
							(BannedStrings.Contains(hit) ? "banned str: " : "cheat str: ") + hit);
				}
				catch
				{
				}
			}
		}
		catch
		{
		}
		return dictionary;
	}

	private static async Task<string?> GetModrinth(string hash)
	{
		_ = 3;
		try
		{
			HttpResponseMessage httpResponseMessage = await Http.GetAsync("https://api.modrinth.com/v2/version_file/" + hash).ConfigureAwait(continueOnCapturedContext: false);
			if (!httpResponseMessage.IsSuccessStatusCode)
			{
				return null;
			}
			if (!JsonDocument.Parse(await httpResponseMessage.Content.ReadAsStringAsync().ConfigureAwait(continueOnCapturedContext: false)).RootElement.TryGetProperty("project_id", out var value))
			{
				return null;
			}
			HttpResponseMessage httpResponseMessage2 = await Http.GetAsync("https://api.modrinth.com/v2/project/" + value.GetString()).ConfigureAwait(continueOnCapturedContext: false);
			if (!httpResponseMessage2.IsSuccessStatusCode)
			{
				return null;
			}
			return JsonDocument.Parse(await httpResponseMessage2.Content.ReadAsStringAsync().ConfigureAwait(continueOnCapturedContext: false)).RootElement.GetProperty("title").GetString();
		}
		catch
		{
			return null;
		}
	}

	private static async Task<string?> GetMegabase(string hash)
	{
		_ = 1;
		try
		{
			HttpResponseMessage httpResponseMessage = await Http.GetAsync("https://megabase.vercel.app/api/query?hash=" + hash).ConfigureAwait(continueOnCapturedContext: false);
			if (!httpResponseMessage.IsSuccessStatusCode)
			{
				return null;
			}
			JsonDocument jsonDocument = JsonDocument.Parse(await httpResponseMessage.Content.ReadAsStringAsync().ConfigureAwait(continueOnCapturedContext: false));
			if (jsonDocument.RootElement.TryGetProperty("error", out var _))
			{
				return null;
			}
			if (jsonDocument.RootElement.TryGetProperty("data", out var value2) && value2.TryGetProperty("name", out var value3))
			{
				return value3.GetString();
			}
		}
		catch
		{
		}
		return null;
	}

	private void OpenInBytecodeViewer(string jarPath)
	{
		_pendingBcvFile = jarPath;
		_showBcvAction?.Invoke();
		if (_openJarInBcv != null)
		{
			_pendingBcvFile = null;
			_openJarInBcv(jarPath);
		}
	}

	private static string GetFileIcon(string name)
	{
		switch (Path.GetExtension(name).ToLowerInvariant())
		{
		case ".jar":
			return "☕";
		case ".zip":
		case ".rar":
		case ".tar":
		case ".7z":
		case ".gz":
			return "\ud83d\udce6";
		case ".exe":
		case ".msi":
		case ".bat":
		case ".cmd":
			return "⚙";
		case ".cpp":
		case ".cs":
		case ".py":
		case ".js":
		case ".ts":
		case ".java":
		case ".c":
		case ".h":
			return "\ud83d\udcdd";
		case ".cfg":
		case ".xml":
		case ".yml":
		case ".ini":
		case ".yaml":
		case ".json":
		case ".toml":
			return "\ud83d\udd27";
		case ".txt":
		case ".log":
		case ".md":
			return "\ud83d\udcc4";
		case ".jpg":
		case ".bmp":
		case ".ico":
		case ".png":
		case ".gif":
		case ".svg":
		case ".jpeg":
			return "\ud83d\uddbc";
		case ".mp3":
		case ".wav":
		case ".ogg":
		case ".flac":
			return "\ud83c\udfb5";
		case ".mp4":
		case ".mkv":
		case ".mov":
		case ".avi":
			return "\ud83c\udfac";
		case ".pdf":
			return "\ud83d\udcd5";
		case ".dll":
		case ".so":
		case ".dylib":
			return "\ud83d\udd29";
		case ".class":
			return "☕";
		default:
			return "\ud83d\udcc4";
		}
	}

	private static string SourceLabel(string url)
	{
		if (string.IsNullOrWhiteSpace(url))
		{
			return "";
		}
		url = url.Trim();
		if (url.Contains("t.me") || url.Contains("telegram"))
		{
			return "\ud83d\udcf1 Telegram  " + url;
		}
		if (url.Contains("discord"))
		{
			return "\ud83d\udcac Discord  " + url;
		}
		if (url.Contains("modrinth"))
		{
			return "✅ Modrinth  " + url;
		}
		if (url.Contains("curseforge"))
		{
			return "\ud83d\udd25 CurseForge  " + url;
		}
		if (url.Contains("github"))
		{
			return "\ud83d\udc19 GitHub  " + url;
		}
		if (url.Contains("mediafire"))
		{
			return "\ud83d\udce6 MediaFire  " + url;
		}
		if (url.Contains("mega.nz") || url.Contains("mega.co"))
		{
			return "☁ Mega  " + url;
		}
		if (url.Contains("vk.com"))
		{
			return "\ud83d\udcd8 VK  " + url;
		}
		if (url.StartsWith("http"))
		{
			return "\ud83c\udf10 " + url;
		}
		return url;
	}

	private Panel BuildFileSearchPanel()
	{
		Panel panel = new Panel
		{
			Dock = DockStyle.Fill,
			BackColor = C.Bg
		};
		Panel panel2 = new Panel
		{
			Height = 50,
			Dock = DockStyle.Top,
			BackColor = C.TopBar
		};
		Panel value = new Panel
		{
			Height = 1,
			Dock = DockStyle.Bottom,
			BackColor = C.Border
		};
		panel2.Controls.Add(value);
		panel2.Controls.Add(new Label
		{
			Text = "File Search",
			ForeColor = C.T1,
			Font = new Font("Segoe UI", 12f, FontStyle.Bold),
			AutoSize = true,
			Location = new Point(22, 13)
		});
		Panel panel3 = new Panel
		{
			Height = 46,
			Dock = DockStyle.Top,
			BackColor = C.Bg,
			Padding = new Padding(22, 8, 22, 0)
		};
		RoundInput searchInput = new RoundInput
		{
			Dock = DockStyle.Fill,
			Cursor = Cursors.IBeam
		};
		searchInput.Box.PlaceholderText = "Search files on all disks...";
		panel3.Controls.Add(searchInput);
		Label statusLbl = new Label
		{
			Dock = DockStyle.Top,
			Height = 24,
			BackColor = C.Bg,
			ForeColor = C.T2,
			Font = new Font("Segoe UI", 8.5f),
			TextAlign = ContentAlignment.MiddleLeft,
			Padding = new Padding(24, 0, 0, 0),
			Text = "Press Enter or click Index to scan all disks"
		};
		Panel value2 = new Panel
		{
			Height = 1,
			Dock = DockStyle.Top,
			BackColor = C.Border
		};
		FlatBtn btnIndex = new FlatBtn("⚡ Index", C.Accent, C.Bg, C.AccHov)
		{
			Size = new Size(90, 28),
			Location = new Point(0, 0)
		};
		btnIndex.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
		ProgressBar fsPb = new ProgressBar
		{
			Height = 4,
			Dock = DockStyle.Top,
			Minimum = 0,
			Maximum = 100,
			Value = 0,
			Style = ProgressBarStyle.Marquee,
			Visible = false
		};
		DarkListView fsLv = new DarkListView
		{
			Dock = DockStyle.Fill,
			BackColor = C.Card,
			ForeColor = C.T1,
			Font = new Font("Segoe UI", 9f),
			BorderStyle = BorderStyle.None,
			View = View.Details,
			FullRowSelect = true,
			GridLines = false,
			HideSelection = false,
			AllowColumnReorder = true,
			OwnerDraw = true,
			HeaderStyle = ColumnHeaderStyle.Clickable,
			VirtualMode = true
		};
		fsLv.Columns.Add("Name", 280, HorizontalAlignment.Left);
		fsLv.Columns.Add("Path", 380, HorizontalAlignment.Left);
		fsLv.Columns.Add("Size", 70, HorizontalAlignment.Right);
		fsLv.Columns.Add("Modified", 140, HorizontalAlignment.Left);
		fsLv.Resize += delegate
		{
			ResizeFsColumns();
		};
		fsLv.ColumnWidthChanged += delegate
		{
			fsLv.Invalidate();
			ResizeFsColumns();
		};
		fsLv.DrawColumnHeader += delegate(object? _, DrawListViewColumnHeaderEventArgs e)
		{
			e.Graphics.FillRectangle(new SolidBrush(C.HeaderBg), e.Bounds);
			using Pen pen = new Pen(C.Border);
			e.Graphics.DrawRectangle(pen, new Rectangle(e.Bounds.X, e.Bounds.Y, e.Bounds.Width - 1, e.Bounds.Height - 1));
			using StringFormat format = new StringFormat
			{
				LineAlignment = StringAlignment.Center,
				Trimming = StringTrimming.EllipsisCharacter
			};
			e.Graphics.DrawString(e.Header.Text, new Font("Segoe UI", 8.5f, FontStyle.Bold), new SolidBrush(C.T2), new Rectangle(e.Bounds.X + 6, e.Bounds.Y, e.Bounds.Width - 8, e.Bounds.Height), format);
		};
		fsLv.DrawItem += delegate(object? _, DrawListViewItemEventArgs e)
		{
			e.DrawDefault = true;
		};
		fsLv.DrawSubItem += delegate(object? _, DrawListViewSubItemEventArgs e)
		{
			bool selected = e.Item.Selected;
			Color color = (selected ? Color.FromArgb(48, C.Accent) : ((e.ItemIndex % 2 == 0) ? C.Card : C.RowAlt));
			e.Graphics.FillRectangle(new SolidBrush(color), e.Bounds);
			Color color2 = (selected ? Color.White : ((e.ColumnIndex == 0) ? C.T1 : C.T2));
			using StringFormat format = new StringFormat
			{
				LineAlignment = StringAlignment.Center,
				Trimming = StringTrimming.EllipsisCharacter
			};
			e.Graphics.DrawString(e.SubItem.Text, fsLv.Font, new SolidBrush(color2), new RectangleF(e.Bounds.X + 4, e.Bounds.Y, e.Bounds.Width - 6, e.Bounds.Height), format);
		};
		fsLv.MouseDoubleClick += delegate(object? _, MouseEventArgs e)
		{
			ListViewHitTestInfo listViewHitTestInfo = fsLv.HitTest(e.Location);
			if (listViewHitTestInfo.Item != null)
			{
				string text = ((listViewHitTestInfo.Item.SubItems.Count > 1) ? listViewHitTestInfo.Item.SubItems[1].Text : "");
				if (Directory.Exists(text))
				{
					Process.Start("explorer.exe", text);
				}
				else if (File.Exists(text))
				{
					Process.Start("explorer.exe", "/select,\"" + text + "\"");
				}
			}
		};
		List<NtfsSearcher.FileEntry> _allEntries = new List<NtfsSearcher.FileEntry>();
		List<NtfsSearcher.FileEntry> _filtered = new List<NtfsSearcher.FileEntry>();
		CancellationTokenSource _cts = null;
		fsLv.RetrieveVirtualItem += delegate(object? _, RetrieveVirtualItemEventArgs e)
		{
			if (e.ItemIndex < 0 || e.ItemIndex >= _filtered.Count)
			{
				e.Item = new ListViewItem("");
			}
			else
			{
				NtfsSearcher.FileEntry fileEntry = _filtered[e.ItemIndex];
				string path = fileEntry.Path;
				string text = Path.GetDirectoryName(path) ?? path;
				string text2 = (string.IsNullOrEmpty(fileEntry.Name) ? Path.GetFileName(path) : fileEntry.Name);
				string text3 = (fileEntry.IsDir ? "\ud83d\udcc1" : GetFileIcon(text2));
				string text4 = (fileEntry.IsDir ? "" : ((fileEntry.Size > 0) ? $"{fileEntry.Size / 1024} KB" : "< 1 KB"));
				string text5 = ((fileEntry.Modified != DateTime.MinValue) ? fileEntry.Modified.ToString("dd.MM.yyyy HH:mm") : "-");
				e.Item = new ListViewItem(new string[4]
				{
					text3 + " " + text2,
					text,
					text4,
					text5
				});
			}
		};
		searchInput.Box.TextChanged += delegate
		{
			ApplyFilter(searchInput.Box.Text);
		};
		btnIndex.Click += async delegate
		{
			await DoIndex();
		};
		searchInput.Box.KeyDown += async delegate(object? _, KeyEventArgs e)
		{
			if (e.KeyCode == Keys.Return && _allEntries.Count == 0)
			{
				await DoIndex();
			}
		};
		panel.VisibleChanged += async delegate
		{
			if (panel.Visible && _allEntries.Count == 0 && btnIndex.Enabled)
			{
				await DoIndex();
			}
		};
		Panel panel4 = new Panel
		{
			Height = 38,
			Dock = DockStyle.Top,
			BackColor = C.Bg,
			Padding = new Padding(22, 5, 0, 0)
		};
		panel4.Controls.Add(btnIndex);
		panel.Controls.Add(fsLv);
		panel.Controls.Add(fsPb);
		panel.Controls.Add(value2);
		panel.Controls.Add(statusLbl);
		panel.Controls.Add(panel4);
		panel.Controls.Add(panel3);
		panel.Controls.Add(panel2);
		return panel;
		void ApplyFilter(string query)
		{
			if (_allEntries.Count == 0)
			{
				statusLbl.Text = "Press ⚡ Index to scan all disks first";
			}
			else
			{
				_filtered = (string.IsNullOrWhiteSpace(query) ? _allEntries : _allEntries.Where((NtfsSearcher.FileEntry e) => MatchEntry(e, query)).ToList());
				fsLv.VirtualListSize = _filtered.Count;
				fsLv.Invalidate();
				statusLbl.Text = $"{_filtered.Count:N0} results  (indexed: {_allEntries.Count:N0})  " + "| Операторы: size:>1mb  ext:jar  dm:today  !keyword  *.txt";
			}
		}
		async Task DoIndex()
		{
			_cts?.Cancel();
			_cts = new CancellationTokenSource();
			btnIndex.Enabled = false;
			fsPb.Visible = true;
			fsPb.Style = ProgressBarStyle.Marquee;
			statusLbl.Text = "Indexing all NTFS disks...";
			_allEntries.Clear();
			_filtered.Clear();
			fsLv.VirtualListSize = 0;
			try
			{
				_allEntries = await NtfsSearcher.ScanAllVolumesAsync(delegate(int count)
				{
					if (fsLv.IsHandleCreated)
					{
						fsLv.BeginInvoke(delegate
						{
							statusLbl.Text = $"Indexed {count:N0} files...";
						});
					}
				}, _cts.Token);
				ApplyFilter(searchInput.Box.Text);
			}
			catch (OperationCanceledException)
			{
				statusLbl.Text = "Cancelled.";
			}
			catch (Exception ex2)
			{
				statusLbl.Text = "Error: " + ex2.Message;
			}
			finally
			{
				fsPb.Visible = false;
				btnIndex.Enabled = true;
			}
		}
		static bool MatchDate(DateTime dt, string spec)
		{
			if (dt == DateTime.MinValue)
			{
				return false;
			}
			spec = spec.ToLowerInvariant().Trim();
			DateTime today = DateTime.Today;
			switch (spec)
			{
			case "today":
				return dt.Date == today;
			case "yesterday":
				return dt.Date == today.AddDays(-1.0);
			case "thisweek":
				return dt >= today.AddDays(0 - today.DayOfWeek);
			case "thismonth":
				if (dt.Year == today.Year)
				{
					return dt.Month == today.Month;
				}
				return false;
			case "thisyear":
				return dt.Year == today.Year;
			default:
			{
				if (spec.StartsWith("last") && spec.EndsWith("days"))
				{
					string text = spec;
					if (int.TryParse(text.Substring(4, text.Length - 4 - 4), out var result))
					{
						return dt >= today.AddDays(-result);
					}
				}
				if (int.TryParse(spec, out var result2))
				{
					return dt.Year == result2;
				}
				return false;
			}
			}
		}
		static bool MatchEntry(NtfsSearcher.FileEntry fe, string query)
		{
			if (string.IsNullOrWhiteSpace(query))
			{
				return true;
			}
			string[] array = query.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
			foreach (string text in array)
			{
				bool num = text.StartsWith('!');
				string text2;
				if (!num)
				{
					text2 = text;
				}
				else
				{
					string text3 = text;
					text2 = text3.Substring(1, text3.Length - 1);
				}
				string text4 = text2;
				bool flag;
				if (text4.StartsWith("size:", StringComparison.OrdinalIgnoreCase))
				{
					long size = fe.Size;
					string text3 = text4;
					flag = MatchSize(size, text3.Substring(5, text3.Length - 5));
				}
				else if (text4.StartsWith("ext:", StringComparison.OrdinalIgnoreCase))
				{
					string value3 = Path.GetExtension(fe.Name).TrimStart('.').ToLowerInvariant();
					string text3 = text4;
					flag = text3.Substring(4, text3.Length - 4).ToLowerInvariant().Split(',')
						.Contains(value3);
				}
				else if (!text4.StartsWith("dm:", StringComparison.OrdinalIgnoreCase))
				{
					flag = (text4.Equals("folder:", StringComparison.OrdinalIgnoreCase) ? fe.IsDir : (text4.Equals("file:", StringComparison.OrdinalIgnoreCase) ? (!fe.IsDir) : ((!text4.Equals("empty:", StringComparison.OrdinalIgnoreCase)) ? (text4.Contains('*') ? MatchWildcard(fe.Name, text4) : fe.Name.Contains(text4, StringComparison.OrdinalIgnoreCase)) : (fe.Size == 0))));
				}
				else
				{
					DateTime modified = fe.Modified;
					string text3 = text4;
					flag = MatchDate(modified, text3.Substring(3, text3.Length - 3));
				}
				if (num ? flag : (!flag))
				{
					return false;
				}
			}
			return true;
		}
		static bool MatchSize(long bytes, string spec)
		{
			spec = spec.ToLowerInvariant().Trim();
			try
			{
				if (spec.StartsWith(">="))
				{
					string text = spec;
					return bytes >= ParseSz(text.Substring(2, text.Length - 2));
				}
				if (spec.StartsWith("<="))
				{
					string text = spec;
					return bytes <= ParseSz(text.Substring(2, text.Length - 2));
				}
				if (spec.StartsWith(">"))
				{
					string text = spec;
					return bytes > ParseSz(text.Substring(1, text.Length - 1));
				}
				if (spec.StartsWith("<"))
				{
					string text = spec;
					return bytes < ParseSz(text.Substring(1, text.Length - 1));
				}
				if (spec.Contains('-'))
				{
					string[] array = spec.Split('-');
					return bytes >= ParseSz(array[0]) && bytes <= ParseSz(array[1]);
				}
				return bytes == ParseSz(spec);
			}
			catch
			{
				return false;
			}
		}
		static bool MatchWildcard(string name, string pattern)
		{
			string pattern2 = "^" + Regex.Escape(pattern).Replace("\\*", ".*").Replace("\\?", ".") + "$";
			return Regex.IsMatch(name, pattern2, RegexOptions.IgnoreCase);
		}
		static long ParseSz(string s)
		{
			if (s.EndsWith("gb"))
			{
				string text = s;
				return (long)(double.Parse(text.Substring(0, text.Length - 2)) * 1024.0 * 1024.0 * 1024.0);
			}
			if (s.EndsWith("mb"))
			{
				string text = s;
				return (long)(double.Parse(text.Substring(0, text.Length - 2)) * 1024.0 * 1024.0);
			}
			if (s.EndsWith("kb"))
			{
				string text = s;
				return (long)(double.Parse(text.Substring(0, text.Length - 2)) * 1024.0);
			}
			if (long.TryParse(s, out var result))
			{
				return result;
			}
			return 0L;
		}
		void ResizeFsColumns()
		{
			if (fsLv.Columns.Count >= 4)
			{
				int num = 0;
				for (int i = 0; i < 3; i++)
				{
					num += fsLv.Columns[i].Width;
				}
				int num2 = fsLv.ClientSize.Width - num - 2;
				if (num2 > 80)
				{
					fsLv.Columns[3].Width = num2;
				}
			}
		}
	}

	private static ImageList CreateBcvTreeIcons()
	{
		return new ImageList
		{
			ColorDepth = ColorDepth.Depth32Bit,
			ImageSize = new Size(16, 16),
			Images = 
			{
				(Image)DrawBcvTreeIcon(C.Accent, "J"),
				(Image)DrawBcvTreeIcon(Color.FromArgb(220, 180, 80), null, folder: true),
				(Image)DrawBcvTreeIcon(Color.FromArgb(86, 156, 214), "C"),
				(Image)DrawBcvTreeIcon(Color.FromArgb(120, 200, 120), "{"),
				(Image)DrawBcvTreeIcon(Color.FromArgb(200, 120, 200), "P"),
				(Image)DrawBcvTreeIcon(Color.FromArgb(140, 140, 155), "F")
			}
		};
	}

	private static Bitmap DrawBcvTreeIcon(Color color, string? letter, bool folder = false)
	{
		Bitmap bitmap = new Bitmap(16, 16);
		using Graphics graphics = Graphics.FromImage(bitmap);
		graphics.SmoothingMode = SmoothingMode.AntiAlias;
		graphics.Clear(Color.Transparent);
		if (folder)
		{
			using SolidBrush brush = new SolidBrush(Color.FromArgb(220, 180, 80));
			graphics.FillRectangle(brush, 1, 6, 13, 8);
			graphics.FillRectangle(brush, 1, 4, 7, 3);
		}
		else
		{
			using SolidBrush brush2 = new SolidBrush(color);
			using GraphicsPath path = C.RoundRect(new Rectangle(2, 2, 12, 12), 2);
			graphics.FillPath(brush2, path);
			if (!string.IsNullOrEmpty(letter))
			{
				using SolidBrush brush3 = new SolidBrush(Color.FromArgb(10, 10, 12));
				using Font font = new Font("Segoe UI", 6.5f, FontStyle.Bold);
				graphics.DrawString(letter, font, brush3, new RectangleF(0f, 0f, 16f, 16f), new StringFormat
				{
					Alignment = StringAlignment.Center,
					LineAlignment = StringAlignment.Center
				});
			}
		}
		return bitmap;
	}

	private static void ConfigureSplitContainer(SplitContainer sc, int panel1Min, int panel2Min, Func<SplitContainer, int>? preferredDistance = null)
	{
		bool applied = false;
		sc.HandleCreated += delegate
		{
			sc.BeginInvoke(Apply);
		};
		sc.Resize += delegate
		{
			Apply();
		};
		void Apply()
		{
			if (applied || !sc.IsHandleCreated || sc.IsDisposed)
			{
				return;
			}
			try
			{
				int num = ((sc.Orientation == Orientation.Vertical) ? sc.Width : sc.Height);
				if (num > sc.SplitterWidth + 40)
				{
					int num2 = Math.Min(panel1Min, Math.Max(25, (num - sc.SplitterWidth) / 3));
					int num3 = Math.Min(panel2Min, Math.Max(25, (num - sc.SplitterWidth) / 3));
					sc.Panel1MinSize = num2;
					sc.Panel2MinSize = num3;
					if (preferredDistance != null)
					{
						int num4 = num - num3 - sc.SplitterWidth;
						if (num4 < num2)
						{
							return;
						}
						sc.SplitterDistance = Math.Clamp(preferredDistance(sc), num2, num4);
					}
					applied = true;
				}
			}
			catch
			{
			}
		}
	}

	private Panel BuildBcvPanel()
	{
		Backdrop panel = new Backdrop
		{
			Dock = DockStyle.Fill,
			BackColor = C.Bg,
			Padding = new Padding(28, 0, 28, 24)
		};
		string _lastJarPath = "";
		bool _showImage = false;
		CardPanel toolbar = new CardPanel
		{
			Height = 56,
			Dock = DockStyle.Top
		};
		FlatBtn flatBtn = new FlatBtn("Открыть JAR", C.Input, C.T1, C.NavHover)
		{
			Size = new Size(118, 34),
			Location = new Point(12, 11)
		};
		Label lblJar = new Label
		{
			Text = "Файл не выбран",
			ForeColor = C.T2,
			Font = new Font("Segoe UI", 9f),
			AutoSize = false,
			Location = new Point(144, 0),
			Size = new Size(420, 56),
			TextAlign = ContentAlignment.MiddleLeft
		};
		Label lblHint = new Label
		{
			Text = "Перетащите файл .jar в окно",
			ForeColor = C.T2,
			Font = new Font("Segoe UI", 8.5f),
			AutoSize = true,
			Anchor = (AnchorStyles.Top | AnchorStyles.Right)
		};
		toolbar.Controls.Add(flatBtn);
		toolbar.Controls.Add(lblJar);
		toolbar.Controls.Add(lblHint);
		toolbar.Resize += delegate
		{
			lblHint.Location = new Point(toolbar.Width - lblHint.Width - Px(20), (toolbar.Height - lblHint.Height) / 2);
			lblJar.AutoEllipsis = true;
			lblJar.Width = Math.Max(0, lblHint.Left - lblJar.Left - Px(8));
		};
		Backdrop tabsBar = new Backdrop
		{
			Height = 30,
			Dock = DockStyle.Top,
			BackColor = C.Bg,
			Visible = false
		};
		FlowLayoutPanel tabsFlow = new FlowLayoutPanel
		{
			Dock = DockStyle.Fill,
			BackColor = C.Bg,
			AutoScroll = true,
			WrapContents = false,
			FlowDirection = FlowDirection.LeftToRight,
			Padding = new Padding(4, 4, 4, 0)
		};
		tabsBar.Controls.Add(tabsFlow);
		List<(string Path, TreeNode Root, string Flags)> openJars = new List<(string, TreeNode, string)>();
		string activeJarPath = null;
		SplitContainer splitContainer = new SplitContainer
		{
			Dock = DockStyle.Fill,
			Orientation = Orientation.Vertical,
			SplitterWidth = 6,
			BackColor = Color.Transparent
		};
		splitContainer.Panel1.BackColor = Color.Transparent;
		splitContainer.Panel2.BackColor = Color.Transparent;
		splitContainer.Panel1.Padding = new Padding(0, 10, 5, 0);
		splitContainer.Panel2.Padding = new Padding(5, 10, 0, 0);
		Panel panel2 = new Panel
		{
			Height = 38,
			Dock = DockStyle.Top,
			BackColor = Color.Transparent
		};
		panel2.Controls.Add(new Label
		{
			Text = "Файлы",
			ForeColor = C.T1,
			Font = new Font("Segoe UI", 10f, FontStyle.Bold),
			AutoSize = true,
			Location = new Point(8, 9)
		});
		Label lblFlags = new Label
		{
			Text = "",
			ForeColor = C.Red,
			Font = new Font("Segoe UI", 8f),
			AutoSize = true,
			Location = new Point(75, 12),
			MaximumSize = new Size(155, 20)
		};
		panel2.Controls.Add(lblFlags);
		ImageList imageList = CreateBcvTreeIcons();
		TreeView tree = new TreeView
		{
			BackColor = C.Card,
			ForeColor = C.T1,
			Font = new Font("Segoe UI", 9f),
			BorderStyle = BorderStyle.None,
			ShowLines = true,
			ShowPlusMinus = true,
			ShowRootLines = true,
			FullRowSelect = true,
			HideSelection = false,
			Visible = false,
			AllowDrop = true,
			ImageList = imageList,
			ItemHeight = Px(22),
			Indent = Px(20),
			LineColor = C.Border,
			ShowNodeToolTips = true
		};
		Panel treeHost = new Panel
		{
			Dock = DockStyle.Fill,
			BackColor = C.Card,
			Padding = new Padding(2, 4, 2, 4)
		};
		GlowScrollAttach.AttachTree(treeHost, tree);
		Panel dropZone = new Panel
		{
			Dock = DockStyle.Fill,
			BackColor = Color.Transparent,
			AllowDrop = true,
			Cursor = Cursors.Hand
		};
		dropZone.Controls.Add(new Label
		{
			Text = "Перетащите .jar сюда\nили нажмите для выбора",
			ForeColor = C.T2,
			Font = new Font("Segoe UI", 10f),
			TextAlign = ContentAlignment.MiddleCenter,
			Dock = DockStyle.Fill
		});
		CardPanel cardPanel = new CardPanel
		{
			Padding = new Padding(10, 4, 10, 10),
			Dock = DockStyle.Fill
		};
		cardPanel.Controls.Add(treeHost);
		cardPanel.Controls.Add(dropZone);
		cardPanel.Controls.Add(panel2);
		RichTextBox viewerOut = new RichTextBox
		{
			BackColor = C.CodeBg,
			ForeColor = C.T1,
			Font = new Font("Consolas", 10f),
			ReadOnly = true,
			BorderStyle = BorderStyle.None,
			WordWrap = false,
			AllowDrop = true
		};
		Label viewStatus = new Label
		{
			Dock = DockStyle.Fill,
			ForeColor = C.T2,
			Font = new Font("Segoe UI", 8.5f),
			TextAlign = ContentAlignment.MiddleLeft,
			Padding = new Padding(8, 0, 0, 0),
			Text = "Выберите файл в дереве"
		};
		_bcvStatus = viewStatus;
		Panel panel3 = new Panel
		{
			Height = 38,
			Dock = DockStyle.Top,
			BackColor = Color.Transparent
		};
		panel3.Controls.Add(viewStatus);
		panel3.Controls.Add(new Label
		{
			Text = "Просмотр",
			Dock = DockStyle.Left,
			Width = 102,
			ForeColor = C.T1,
			Font = new Font("Segoe UI", 10f, FontStyle.Bold),
			TextAlign = ContentAlignment.MiddleLeft,
			Padding = new Padding(8, 0, 0, 0)
		});
		Panel textPane = new Panel
		{
			Dock = DockStyle.Fill,
			BackColor = Color.Transparent
		};
		Panel panel4 = new Panel
		{
			Dock = DockStyle.Fill,
			BackColor = C.CodeBg
		};
		GlowScrollAttach.AttachText(panel4, viewerOut);
		textPane.Controls.Add(panel4);
		textPane.Controls.Add(panel3);
		PictureBox imgPreview = new PictureBox
		{
			Dock = DockStyle.Fill,
			BackColor = C.CodeBg,
			SizeMode = PictureBoxSizeMode.Zoom,
			Visible = false
		};
		Panel imgPanel = new Panel
		{
			Dock = DockStyle.Fill,
			BackColor = C.CodeBg,
			Visible = false
		};
		imgPanel.Controls.Add(imgPreview);
		CardPanel cardPanel2 = new CardPanel
		{
			Dock = DockStyle.Fill,
			Padding = new Padding(10, 4, 10, 10)
		};
		cardPanel2.Controls.Add(textPane);
		cardPanel2.Controls.Add(imgPanel);
		splitContainer.Panel1.Controls.Add(cardPanel);
		splitContainer.Panel2.Controls.Add(cardPanel2);
		ConfigureSplitContainer(splitContainer, Px(120), Px(100), s => Math.Min(Px(260), s.Width / 3));
		flatBtn.Click += delegate
		{
			BrowseJar();
		};
		dropZone.Click += delegate
		{
			BrowseJar();
		};
		dropZone.Controls[0].Click += (_, _) => BrowseJar();
		lblHint.Cursor = Cursors.Hand;
		lblHint.Click += delegate
		{
			BrowseJar();
		};
		Control[] array = new Control[13]
		{
			panel, toolbar, tabsBar, splitContainer, cardPanel, cardPanel2, dropZone, treeHost, tree, viewerOut,
			panel4, textPane, imgPanel
		};
		foreach (Control ctrl in array)
		{
			SetupDrop(ctrl);
		}
		tree.AfterSelect += delegate(object? _, TreeViewEventArgs e)
		{
			if (e.Node != null)
			{
				string text = ((!string.IsNullOrEmpty(e.Node.Name)) ? Path.GetFileName(e.Node.Name) : CleanNodeLabel(e.Node.Text));
				string text2 = ((!string.IsNullOrEmpty(e.Node.Name)) ? e.Node.Name : text);
				_showImage = false;
				if (e.Node.Tag is string content)
				{
					ShowTextContent(content, text, viewerOut);
					viewStatus.Text = text2;
					RefreshView();
				}
				else if (e.Node.Tag is byte[] bytes)
				{
					if (IsImageFile(text))
					{
						ShowImageContent(bytes, text, imgPreview);
						_showImage = true;
						viewStatus.Text = text2;
						RefreshView();
					}
					else
					{
						if (text.EndsWith(".class", StringComparison.OrdinalIgnoreCase))
						{
							viewerOut.Clear();
							viewStatus.Text = "Декомпиляция…";
							_ = DecompileWithFernflower(e.Node, _lastJarPath, viewerOut, viewStatus);
						}
						else
						{
							ShowTextContent(TryReadText(bytes), text, viewerOut);
							viewStatus.Text = text2;
						}
						RefreshView();
					}
				}
			}
		};
		panel.VisibleChanged += delegate
		{
			if (panel.Visible && tree.Nodes.Count <= 0)
			{
				if (!string.IsNullOrEmpty(_pendingBcvFile) && File.Exists(_pendingBcvFile))
				{
					string pendingBcvFile = _pendingBcvFile;
					_pendingBcvFile = null;
					OpenJar(pendingBcvFile);
				}
				else
				{
					string text = _pathBox.Box.Text.Trim();
					if (File.Exists(text) && text.EndsWith(".jar", StringComparison.OrdinalIgnoreCase))
					{
						OpenJar(text);
					}
				}
			}
		};
		_openJarInBcv = OpenJar;
		panel.Controls.Add(splitContainer);
		panel.Controls.Add(tabsBar);
		panel.Controls.Add(toolbar);
		dropZone.Visible = true;
		treeHost.Visible = false;
		return panel;
		void BrowseJar()
		{
			using OpenFileDialog openFileDialog = new OpenFileDialog
			{
				Filter = "JAR files (*.jar)|*.jar",
				Title = "Выберите файл JAR"
			};
			if (openFileDialog.ShowDialog() == DialogResult.OK)
			{
				OpenJar(openFileDialog.FileName);
			}
		}
		void CloseJarTab(string path)
		{
			path = Path.GetFullPath(path);
			int num2 = openJars.FindIndex(((string Path, TreeNode Root, string Flags) x) => string.Equals(x.Path, path, StringComparison.OrdinalIgnoreCase));
			if (num2 >= 0)
			{
				openJars.RemoveAt(num2);
				if (openJars.Count == 0)
				{
					activeJarPath = null;
					_lastJarPath = "";
					tree.Nodes.Clear();
					lblJar.Text = "Файл не выбран";
					lblJar.ForeColor = C.T2;
					lblFlags.Text = "";
					dropZone.Visible = true;
					treeHost.Visible = false;
					viewerOut.Clear();
					viewStatus.Text = "Выберите файл в дереве";
					_showImage = false;
					RefreshView();
					RefreshTabs();
				}
				else if (string.Equals(activeJarPath, path, StringComparison.OrdinalIgnoreCase))
				{
					SwitchJar(openJars[Math.Min(num2, openJars.Count - 1)].Path);
				}
				else
				{
					RefreshTabs();
				}
			}
		}
		static bool IsImageFile(string name)
		{
			if (!name.EndsWith(".png", StringComparison.OrdinalIgnoreCase) && !name.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) && !name.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase) && !name.EndsWith(".gif", StringComparison.OrdinalIgnoreCase) && !name.EndsWith(".bmp", StringComparison.OrdinalIgnoreCase))
			{
				return name.EndsWith(".ico", StringComparison.OrdinalIgnoreCase);
			}
			return true;
		}
		void OpenJar(string path)
		{
			path = Path.GetFullPath(path);
			if (openJars.Any<(string, TreeNode, string)>(((string Path, TreeNode Root, string Flags) x) => string.Equals(x.Path, path, StringComparison.OrdinalIgnoreCase)))
			{
				SwitchJar(path);
			}
			else
			{
				(TreeNode root, int suspiciousCount) tuple = BuildJarTreeNode(path, tree.Font);
				TreeNode item = tuple.root;
				int item2 = tuple.suspiciousCount;
				string item3 = ((item2 > 0) ? $"⚠ {item2} inspect" : "");
				openJars.Add((path, item, item3));
				SwitchJar(path);
			}
		}
		void RefreshTabs()
		{
			tabsFlow.SuspendLayout();
			tabsFlow.Controls.Clear();
			foreach (var item4 in openJars)
			{
				bool active = string.Equals(item4.Path, activeJarPath, StringComparison.OrdinalIgnoreCase);
				Panel pill = new Panel
				{
					Height = 22,
					AutoSize = true,
					AutoSizeMode = AutoSizeMode.GrowAndShrink,
					BackColor = (active ? C.NavActive : C.Input),
					Padding = new Padding(8, 2, 4, 2),
					Margin = new Padding(0, 0, 6, 0),
					Cursor = Cursors.Hand
				};
				pill.Paint += delegate(object? _, PaintEventArgs e)
				{
					if (!active)
					{
						return;
					}
					using Pen pen = new Pen(C.Accent, 1.5f);
					e.Graphics.DrawLine(pen, 0, pill.Height - 1, pill.Width, pill.Height - 1);
				};
				string tabPath = item4.Path;
				Label lblTab = new Label
				{
					Text = Path.GetFileName(item4.Path),
					ForeColor = (active ? C.T1 : C.T2),
					Font = new Font("Segoe UI", 8.5f),
					AutoSize = true,
					Location = new Point(0, 2),
					Cursor = Cursors.Hand
				};
				Label btnTabClose = new Label
				{
					Text = "×",
					ForeColor = C.T2,
					Font = new Font("Segoe UI", 10f),
					AutoSize = true,
					Location = new Point(lblTab.Right + 4, 0),
					Cursor = Cursors.Hand,
					Padding = new Padding(2, 0, 0, 0)
				};
				pill.Controls.Add(lblTab);
				pill.Controls.Add(btnTabClose);
				pill.Resize += delegate
				{
					btnTabClose.Location = new Point(lblTab.Right + 4, 0);
				};
				pill.Click += delegate
				{
					Activate();
				};
				lblTab.Click += delegate
				{
					Activate();
				};
				btnTabClose.Click += delegate
				{
					CloseJarTab(tabPath);
				};
				tabsFlow.Controls.Add(pill);
				void Activate()
				{
					SwitchJar(tabPath);
				}
			}
			tabsFlow.ResumeLayout();
			tabsBar.Visible = openJars.Count > 0;
		}
		void RefreshView()
		{
			if (_showImage)
			{
				imgPanel.Visible = true;
				imgPanel.BringToFront();
				textPane.Visible = false;
			}
			else
			{
				imgPanel.Visible = false;
				textPane.Visible = true;
				textPane.BringToFront();
			}
		}
		void SetupDrop(Control control)
		{
			control.AllowDrop = true;
			control.DragEnter += delegate(object? _, DragEventArgs e)
			{
				if (e.Data.GetDataPresent(DataFormats.FileDrop))
				{
					e.Effect = DragDropEffects.Copy;
				}
			};
			control.DragDrop += delegate(object? _, DragEventArgs e)
			{
				if (e.Data.GetDataPresent(DataFormats.FileDrop))
				{
					string text = ((string[])e.Data.GetData(DataFormats.FileDrop)).FirstOrDefault((string f) => f.EndsWith(".jar", StringComparison.OrdinalIgnoreCase));
					if (text != null)
					{
						OpenJar(text);
					}
				}
			};
		}
		void SwitchJar(string path)
		{
			path = Path.GetFullPath(path);
			(string, TreeNode, string) tuple = openJars.First<(string, TreeNode, string)>(((string Path, TreeNode Root, string Flags) x) => string.Equals(x.Path, path, StringComparison.OrdinalIgnoreCase));
			(activeJarPath, _, _) = tuple;
			(_lastJarPath, _, _) = tuple;
			lblJar.Text = Path.GetFileName(tuple.Item1);
			lblJar.ForeColor = C.T1;
			dropZone.Visible = false;
			treeHost.Visible = true;
			tree.Visible = true;
			tree.BeginUpdate();
			tree.Nodes.Clear();
			tree.Nodes.Add(tuple.Item2);
			tuple.Item2.Expand();
			tree.TopNode = tuple.Item2;
			tree.EndUpdate();
			lblFlags.Text = tuple.Item3;
			viewerOut.Clear();
			viewStatus.Text = "Выберите файл в дереве";
			_showImage = false;
			RefreshView();
			RefreshTabs();
		}
	}

	private static string TryReadText(byte[] bytes)
	{
		try
		{
			return Encoding.UTF8.GetString(bytes);
		}
		catch
		{
			return $"// Binary file ({bytes.Length} bytes)";
		}
	}

	private void ShowImageContent(byte[] bytes, string name, PictureBox pic)
	{
		Image? image = pic.Image;
		pic.Image = null;
		image?.Dispose();
		try
		{
			using MemoryStream stream = new MemoryStream(bytes);
			pic.Image = Image.FromStream(stream);
		}
		catch
		{
			pic.Image = null;
		}
	}

	private static string AppDataDir()
	{
		string root = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
		string target = Path.Combine(root, "R-check");
		if (!Directory.Exists(target))
		{
			Directory.CreateDirectory(target);
			foreach (var file in new[] { "verified-cache.json", "curseforge.key" })
			{
				string previous = Path.Combine(root, "Y-check", file);
				if (!File.Exists(previous)) continue;
				try { File.Copy(previous, Path.Combine(target, file), overwrite: false); }
				catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
			}
		}
		return target;
	}

	private static string JavaDownloadUrlFor(int major)
	{
		int value = ((major >= 8) ? major : 21);
		return $"https://api.adoptium.net/v3/installer/latest/{value}/ga/windows/x64/jdk/hotspot/normal/eclipse?project=jdk";
	}

	private static string? FindPortableJava()
	{
		if (_portableJavaCache != null && File.Exists(_portableJavaCache))
		{
			return _portableJavaCache;
		}
		_portableJavaCache = null;
		try
		{
			if (!Directory.Exists(PortableJavaDir))
			{
				return null;
			}
			using IEnumerator<string> enumerator = Directory.EnumerateFiles(PortableJavaDir, "java.exe", SearchOption.AllDirectories).GetEnumerator();
			if (enumerator.MoveNext())
			{
				_portableJavaCache = enumerator.Current;
			}
		}
		catch
		{
		}
		return _portableJavaCache;
	}

	private static string JavaExe()
	{
		return FindPortableJava() ?? "java";
	}

	private static (bool Ok, int? Installed, int Required) JavaState()
	{
		int? javaMajorVersion = GetJavaMajorVersion();
		return (Ok: javaMajorVersion.HasValue && (javaMajorVersion == 0 || javaMajorVersion >= 8), Installed: javaMajorVersion, Required: 8);
	}

	private async Task<bool> EnsureJavaReadyAsync(Action<string>? status = null)
	{
		if (_javaInstalling)
		{
			return false;
		}
		(bool Ok, int? Installed, int Required) st = await Task.Run((Func<(bool, int?, int)>)JavaState).ConfigureAwait(continueOnCapturedContext: false);
		if (st.Ok)
		{
			return true;
		}
		if (_javaPromptShown)
		{
			return false;
		}
		_javaPromptShown = true;
		DialogResult answer = DialogResult.No;
		if (base.InvokeRequired)
		{
			Invoke(prompt);
		}
		else
		{
			prompt();
		}
		if (answer != DialogResult.Yes)
		{
			return false;
		}
		_javaInstalling = true;
		try
		{
			bool ok = await DownloadPortableJavaAsync(status).ConfigureAwait(continueOnCapturedContext: false);
			if (base.InvokeRequired)
			{
				Invoke(done);
			}
			else
			{
				done();
			}
			if (!ok)
			{
				_javaPromptShown = false;
			}
			return ok;
			void done()
			{
				if (ok)
				{
					MessageBox.Show($"Java {21} готова - декомпилятор заработает сразу, перезапуск не нужен.", "Java установлена", MessageBoxButtons.OK, MessageBoxIcon.Asterisk);
				}
				else
				{
					MessageBox.Show("Не удалось скачать Java (нет интернета или блокирует антивирус).\n\nМожно поставить системную вручную: " + JavaDownloadUrlFor(st.Required), "Ошибка загрузки", MessageBoxButtons.OK, MessageBoxIcon.Exclamation);
				}
			}
		}
		finally
		{
			_javaInstalling = false;
		}
		void prompt()
		{
			string text = ((!st.Installed.HasValue) ? "Java не найдена на компьютере." : $"Установлена Java {st.Installed}, а декомпилятору нужна Java {st.Required}+.");
			answer = MessageBox.Show(text + "\n\n" + $"R-check может сам скачать портативную Java {21} (~45 МБ):\n" + "• в свою папку, без установки\n• без прав администратора\n• PATH и системная Java не трогаются\n\nСкачать сейчас?", "Нужна Java", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
		}
	}

	private async Task<bool> DownloadPortableJavaAsync(Action<string>? status)
	{
		string tmpZip = Path.Combine(Path.GetTempPath(), "r-check-jre-" + Guid.NewGuid().ToString("N") + ".zip");
		try
		{
			Directory.CreateDirectory(PortableJavaDir);
			using (HttpClientHandler handler = new HttpClientHandler
			{
				AllowAutoRedirect = true,
				MaxAutomaticRedirections = 10
			})
			{
				using HttpClient cli = new HttpClient(handler)
				{
					Timeout = TimeSpan.FromMinutes(20.0)
				};
				cli.DefaultRequestHeaders.UserAgent.ParseAdd($"R-check/{AppVersion}");
				using HttpResponseMessage resp = await cli.GetAsync("https://api.adoptium.net/v3/binary/latest/21/ga/windows/x64/jre/hotspot/normal/eclipse", HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(continueOnCapturedContext: false);
				resp.EnsureSuccessStatusCode();
				long total = resp.Content.Headers.ContentLength.GetValueOrDefault();
				using Stream src = await resp.Content.ReadAsStreamAsync().ConfigureAwait(continueOnCapturedContext: false);
				using FileStream dst = File.Create(tmpZip);
				byte[] buf = new byte[81920];
				long got = 0L;
				int lastPct = -1;
				while (true)
				{
					int num;
					int read = (num = await src.ReadAsync(buf).ConfigureAwait(continueOnCapturedContext: false));
					if (num <= 0)
					{
						break;
					}
					await dst.WriteAsync(buf.AsMemory(0, read)).ConfigureAwait(continueOnCapturedContext: false);
					got += read;
					int num2 = (int)((total > 0) ? (got * 100 / total) : 0);
					if (num2 != lastPct)
					{
						lastPct = num2;
						status?.Invoke($"Загрузка Java {21}... {num2}%  ({got / 1048576} МБ)");
					}
				}
			}
			status?.Invoke("Распаковка Java...");
			try
			{
				string[] directories = Directory.GetDirectories(PortableJavaDir);
				for (int i = 0; i < directories.Length; i++)
				{
					Directory.Delete(directories[i], recursive: true);
				}
			}
			catch
			{
			}
			ZipFile.ExtractToDirectory(tmpZip, PortableJavaDir, overwriteFiles: true);
			_portableJavaCache = null;
			bool flag = FindPortableJava() != null;
			status?.Invoke(flag ? $"Java {21} готова" : "Java распакована, но java.exe не найден");
			return flag;
		}
		catch (Exception ex)
		{
			status?.Invoke("Java не скачалась: " + ex.Message);
			return false;
		}
		finally
		{
			try
			{
				File.Delete(tmpZip);
			}
			catch
			{
			}
		}
	}

	private static int ClassMajorToJava(int classMajor)
	{
		if (classMajor <= 44)
		{
			return 0;
		}
		return classMajor - 44;
	}

	private static int GetJarRequiredJava(string jarPath)
	{
		int num = 0;
		try
		{
			using ZipArchive zipArchive = ZipFile.OpenRead(jarPath);
			foreach (ZipArchiveEntry entry in zipArchive.Entries)
			{
				if (!entry.FullName.EndsWith(".class", StringComparison.OrdinalIgnoreCase))
				{
					continue;
				}
				using Stream stream = entry.Open();
				byte[] array = new byte[8];
				int i;
				int num2;
				for (i = 0; i < 8; i += num2)
				{
					num2 = stream.Read(array, i, 8 - i);
					if (num2 <= 0)
					{
						break;
					}
				}
				if (i >= 8 && array[0] == 202 && array[1] == 254 && array[2] == 186 && array[3] == 190)
				{
					int num3 = ClassMajorToJava((array[6] << 8) | array[7]);
					if (num3 > num)
					{
						num = num3;
					}
				}
			}
		}
		catch
		{
		}
		return num;
	}

	private static bool LooksLikeJavaVersionError(string stderr)
	{
		if (!string.IsNullOrEmpty(stderr))
		{
			if (!stderr.Contains("UnsupportedClassVersionError", StringComparison.OrdinalIgnoreCase))
			{
				return stderr.Contains("has been compiled by a more recent version", StringComparison.OrdinalIgnoreCase);
			}
			return true;
		}
		return false;
	}

	private void HandleJavaProblem(RichTextBox output, Label status, string title, int requiredJava)
	{
		string url = JavaDownloadUrlFor(requiredJava);
		ShowJavaErrorInViewer(output, status, title, url, requiredJava);
		_javaPromptShown = false;
		_ = EnsureJavaReadyAsync(delegate(string s)
		{
			SetLabelText(status, s);
		});
	}

	private static void SetLabelText(Label lbl, string text)
	{
		if (lbl.IsDisposed)
		{
			return;
		}
		if (lbl.InvokeRequired)
		{
			lbl.BeginInvoke(delegate
			{
				lbl.Text = text;
			});
		}
		else
		{
			lbl.Text = text;
		}
	}

	private static int? GetJavaMajorVersion()
	{
		try
		{
			using Process process = Process.Start(new ProcessStartInfo
			{
				FileName = JavaExe(),
				Arguments = "-version",
				RedirectStandardError = true,
				RedirectStandardOutput = true,
				UseShellExecute = false,
				CreateNoWindow = true
			});
			if (process == null)
			{
				return null;
			}
			string text = process.StandardError.ReadToEnd();
			string text2 = process.StandardOutput.ReadToEnd();
			process.WaitForExit(5000);
			Match match = Regex.Match(text + "\n" + text2, "version\\s+\"(?<v>[\\d._]+)\"", RegexOptions.IgnoreCase);
			if (!match.Success)
			{
				return (process.ExitCode == 0) ? new int?(0) : ((int?)null);
			}
			string value = match.Groups["v"].Value;
			if (value.StartsWith("1."))
			{
				string[] array = value.Split('.');
				if (array.Length >= 2 && int.TryParse(array[1], out var result))
				{
					return result;
				}
			}
			int result2;
			return int.TryParse(value.Split('.', '_')[0], out result2) ? result2 : 0;
		}
		catch
		{
			return null;
		}
	}

	private static void OpenUrl(string url)
	{
		try
		{
			Process.Start(new ProcessStartInfo
			{
				FileName = url,
				UseShellExecute = true
			});
		}
		catch
		{
		}
	}

	private void ShowJavaErrorInViewer(RichTextBox output, Label status, string title, string url, int requiredJava)
	{
		string verText = ((requiredJava > 0) ? $"Java {requiredJava}+" : "новую Java");
		if (base.InvokeRequired)
		{
			Invoke(show);
		}
		else
		{
			show();
		}
		void show()
		{
			output.DetectUrls = true;
			if (!_javaLinkWired)
			{
				output.LinkClicked += delegate(object? _, LinkClickedEventArgs e)
				{
					if (!string.IsNullOrEmpty(e.LinkText))
					{
						OpenUrl(e.LinkText);
					}
				};
				_javaLinkWired = true;
			}
			status.Text = title;
			output.Clear();
			output.SelectionColor = C.Red;
			output.SelectionFont = new Font("Consolas", 11f, FontStyle.Bold);
			output.AppendText(title + "\n\n");
			output.SelectionFont = new Font("Consolas", 10f);
			output.SelectionColor = C.T1;
			output.AppendText("Декомпилятор требует " + verText + ".\nЕсли Java старее или её нет - будет UnsupportedClassVersionError.\n\n");
			output.SelectionColor = C.Accent;
			output.SelectionFont = new Font("Consolas", 10f, FontStyle.Bold);
			output.AppendText($"R-check предложит скачать портативную Java {21} (~45 МБ)\n");
			output.SelectionFont = new Font("Consolas", 10f);
			output.SelectionColor = C.T2;
			output.AppendText("Она ляжет в " + PortableJavaDir + "\nбез установки, без прав администратора и без изменения PATH.\nПосле загрузки декомпиляция заработает сразу - перезапуск не нужен.\n\n");
			output.SelectionColor = C.T2;
			output.AppendText("Если хочешь поставить системную Java вручную - установщик Adoptium:\n");
			output.SelectionColor = Color.FromArgb(80, 160, 255);
			output.AppendText(url + "\n");
		}
	}

	private async Task EnsureFernflower(Label status)
	{
		await EnsureFernflowerJar(FernflowerPath, "https://www.jetbrains.com/intellij-repository/releases/com/jetbrains/intellij/java/java-decompiler-engine/261.23567.138/java-decompiler-engine-261.23567.138.jar", status).ConfigureAwait(continueOnCapturedContext: false);
	}

	private static async Task EnsureFernflowerJar(string path, string url, Label? status, CancellationToken token = default)
	{
		if (File.Exists(path) && new FileInfo(path).Length >= 50000) return;
		if (status != null) SetLabelText(status, "Скачиваю декомпилятор...");
		Directory.CreateDirectory(DecompilerDir);
		string temp = path + "." + Guid.NewGuid().ToString("N");
		try
		{
			byte[] jar = await Http.GetByteArrayAsync(url, token).ConfigureAwait(false);
			await File.WriteAllBytesAsync(temp, jar, token).ConfigureAwait(false);
			using (var zip = ZipFile.OpenRead(temp))
				if (zip.GetEntry("org/jetbrains/java/decompiler/main/decompiler/ConsoleDecompiler.class") == null)
					throw new InvalidDataException("Не найден декомпилятор Fernflower.");
			File.Move(temp, path, true);
		}
		finally { File.Delete(temp); }
	}

	private async Task<string?> PickFernflowerAsync(Label status)
	{
		int? installed = GetJavaMajorVersion();
		if (!installed.HasValue)
		{
			if (!(await EnsureJavaReadyAsync(delegate(string s)
			{
				SetLabelText(status, s);
			}).ConfigureAwait(continueOnCapturedContext: false)))
			{
				return null;
			}
			installed = GetJavaMajorVersion();
			if (!installed.HasValue)
			{
				return null;
			}
		}
		bool flag = installed == 0 || installed >= 21;
		string path = (flag ? FernflowerPath : FernflowerLegacyPath);
		string url = (flag ? "https://www.jetbrains.com/intellij-repository/releases/com/jetbrains/intellij/java/java-decompiler-engine/261.23567.138/java-decompiler-engine-261.23567.138.jar" : "https://www.jetbrains.com/intellij-repository/releases/com/jetbrains/intellij/java/java-decompiler-engine/201.8743.12/java-decompiler-engine-201.8743.12.jar");
		try
		{
			await EnsureFernflowerJar(path, url, status).ConfigureAwait(continueOnCapturedContext: false);
		}
		catch (Exception ex)
		{
			SetLabelText(status, "Декомпилятор не скачался: " + ex.Message);
			return null;
		}
		int jarRequiredJava = GetJarRequiredJava(path);
		if (installed != 0 && jarRequiredJava > 0 && installed < jarRequiredJava)
		{
			if (!(await EnsureJavaReadyAsync(delegate(string s)
			{
				SetLabelText(status, s);
			}).ConfigureAwait(continueOnCapturedContext: false)))
			{
				return null;
			}
			try
			{
				await EnsureFernflowerJar(FernflowerPath, "https://www.jetbrains.com/intellij-repository/releases/com/jetbrains/intellij/java/java-decompiler-engine/261.23567.138/java-decompiler-engine-261.23567.138.jar", status).ConfigureAwait(continueOnCapturedContext: false);
			}
			catch
			{
				return null;
			}
			return FernflowerPath;
		}
		return path;
	}

	private async Task DecompileWithFernflower(TreeNode node, string jarPath, RichTextBox output, Label status)
	{
		if (!((!string.IsNullOrEmpty(node.Name)) ? Path.GetFileName(node.Name) : CleanNodeLabel(node.Text)).EndsWith(".class", StringComparison.OrdinalIgnoreCase))
		{
			return;
		}
		string entryPath = GetNodeFullPath(node);
		if (string.IsNullOrEmpty(entryPath))
		{
			return;
		}
		SetLabelText(status, "Проверяю декомпилятор...");
		string ffJar = await PickFernflowerAsync(status).ConfigureAwait(continueOnCapturedContext: false);
		if (ffJar == null)
		{
			(bool, int?, int) tuple = await Task.Run((Func<(bool, int?, int)>)JavaState).ConfigureAwait(continueOnCapturedContext: false);
			ShowJavaErrorInViewer(output, status, (!tuple.Item2.HasValue) ? "Java не найдена - без неё декомпилятор не работает" : $"Java {tuple.Item2} не подошла декомпилятору", JavaDownloadUrlFor(tuple.Item3), tuple.Item3);
			return;
		}
		if (base.InvokeRequired)
		{
			Invoke(() => status.Text = "Декомпиляция…");
		}
		else
		{
			status.Text = "Декомпиляция…";
		}
		string className = entryPath.Replace('/', '.').Replace(".class", "");
		string tempRoot = Path.Combine(Path.GetTempPath(), "yicheck-ff-" + Guid.NewGuid().ToString("N"));
		string srcDir = Path.Combine(tempRoot, "src");
		string outDir = Path.Combine(tempRoot, "out");
		try
		{
			Directory.CreateDirectory(srcDir);
			Directory.CreateDirectory(outDir);
			string classOnDisk = Path.Combine(srcDir, entryPath.Replace('/', Path.DirectorySeparatorChar));
			Directory.CreateDirectory(Path.GetDirectoryName(classOnDisk));
			if (node.Tag is byte[] bytes)
			{
				await File.WriteAllBytesAsync(classOnDisk, bytes).ConfigureAwait(continueOnCapturedContext: false);
			}
			else
			{
				using ZipArchive zip = ZipFile.OpenRead(jarPath);
				ZipArchiveEntry zipArchiveEntry = zip.GetEntry(entryPath) ?? zip.Entries.FirstOrDefault((ZipArchiveEntry e) => e.FullName.Equals(entryPath, StringComparison.OrdinalIgnoreCase));
				if (zipArchiveEntry == null)
				{
					throw new FileNotFoundException("Class not found in jar: " + entryPath);
				}
				using Stream s = zipArchiveEntry.Open();
				using MemoryStream ms = new MemoryStream();
				await s.CopyToAsync(ms).ConfigureAwait(continueOnCapturedContext: false);
				await File.WriteAllBytesAsync(classOnDisk, ms.ToArray()).ConfigureAwait(continueOnCapturedContext: false);
			}
			string text = $"-dgs=1 -hdc=0 -hes=1 -udv=1 -ump=1 -nls=1 \"-e={jarPath}\" \"{srcDir}\" \"{outDir}\"";
			ProcessStartInfo startInfo = new ProcessStartInfo
			{
				FileName = JavaExe(),
				Arguments = "-cp \"" + ffJar + "\" org.jetbrains.java.decompiler.main.decompiler.ConsoleDecompiler " + text,
				UseShellExecute = false,
				RedirectStandardOutput = true,
				RedirectStandardError = true,
				CreateNoWindow = true
			};
			Process proc = Process.Start(startInfo);
			await proc.StandardOutput.ReadToEndAsync().ConfigureAwait(continueOnCapturedContext: false);
			string stderr = await proc.StandardError.ReadToEndAsync().ConfigureAwait(continueOnCapturedContext: false);
			await proc.WaitForExitAsync().ConfigureAwait(continueOnCapturedContext: false);
			string javaRel = entryPath.Replace(".class", ".java");
			string path = Path.Combine(outDir, javaRel.Replace('/', Path.DirectorySeparatorChar));
			string text2 = ((!File.Exists(path)) ? "" : (await File.ReadAllTextAsync(path).ConfigureAwait(continueOnCapturedContext: false)));
			string code = text2;
			if (string.IsNullOrWhiteSpace(code))
			{
				path = Path.Combine(outDir, javaRel.Replace('$', '.').Replace('/', Path.DirectorySeparatorChar));
				if (File.Exists(path))
				{
					code = await File.ReadAllTextAsync(path).ConfigureAwait(continueOnCapturedContext: false);
				}
			}
			if (string.IsNullOrWhiteSpace(code) && LooksLikeJavaVersionError(stderr))
			{
				int num = GetJarRequiredJava(ffJar);
				if (num <= 0)
				{
					num = 21;
				}
				HandleJavaProblem(output, status, $"UnsupportedClassVersionError - нужна Java {num}+", num);
			}
			else if (base.InvokeRequired)
			{
				Invoke(delegate
				{
					RenderDecompiled(code, string.IsNullOrWhiteSpace(code) ? stderr : "", output, status, className);
				});
			}
			else
			{
				RenderDecompiled(code, string.IsNullOrWhiteSpace(code) ? stderr : "", output, status, className);
			}
		}
		catch (Exception ex)
		{
			if (ex.Message.Contains("java", StringComparison.OrdinalIgnoreCase) || ex.Message.Contains("The system cannot", StringComparison.OrdinalIgnoreCase))
			{
				HandleJavaProblem(output, status, "Java не найдена - её нужно установить", 21);
				return;
			}
			string msg = ex.Message;
			if (base.InvokeRequired)
			{
				Invoke(delegate
				{
					status.Text = msg;
					output.Clear();
					output.SelectionColor = C.Red;
					output.AppendText(msg);
				});
			}
			else
			{
				status.Text = msg;
				output.Clear();
				output.SelectionColor = C.Red;
				output.AppendText(msg);
			}
		}
		finally
		{
			try
			{
				Directory.Delete(tempRoot, recursive: true);
			}
			catch
			{
			}
		}
	}

	private static string GetNodeFullPath(TreeNode node)
	{
		if (!string.IsNullOrEmpty(node.Name) && node.Name.Contains('/'))
		{
			return node.Name.Replace('\\', '/');
		}
		List<string> list = new List<string>();
		for (TreeNode treeNode = node; treeNode != null; treeNode = treeNode.Parent)
		{
			list.Insert(0, CleanNodeLabel(treeNode.Text));
		}
		if (list.Count > 0)
		{
			list.RemoveAt(0);
		}
		return string.Join("/", list);
	}

	private void RenderDecompiled(string code, string err, RichTextBox output, Label status, string cls)
	{
		output.Clear();
		if (string.IsNullOrWhiteSpace(code) && !string.IsNullOrWhiteSpace(err))
		{
			output.SelectionColor = C.Red;
			output.AppendText(err);
			status.Text = "Ошибка декомпиляции";
			return;
		}
		status.Text = "Декомпилирован: " + cls;
		string[] array = code.Split('\n');
		foreach (string line in array)
		{
			string t = line.TrimStart();
			Color selectionColor = C.T1;
			if (t.StartsWith("//") || t.StartsWith("/*") || t.StartsWith("*"))
			{
				selectionColor = C.T2;
			}
			else if (t.StartsWith("import ") || t.StartsWith("package "))
			{
				selectionColor = Color.FromArgb(155, 200, 155);
			}
			else
			{
				if (new string[30]
				{
					"public", "private", "protected", "static", "final", "class", "void", "return", "if", "else",
					"while", "for", "do", "try", "catch", "throw", "new", "this", "super", "instanceof",
					"interface", "abstract", "boolean", "int", "float", "double", "long", "byte", "char", "short"
				}.Any((string k) => t.StartsWith(k + " ") || t == k))
				{
					selectionColor = Color.FromArgb(86, 156, 214);
				}
				if (t.Contains('"') || t.Contains('\''))
				{
					selectionColor = Color.FromArgb(206, 145, 120);
				}
				if (CheatStrings.Any((string s) => line.Contains(s, StringComparison.OrdinalIgnoreCase)))
				{
					selectionColor = C.Red;
				}
			}
			output.SelectionColor = selectionColor;
			output.AppendText(line + "\n");
		}
		output.ScrollToCaret();
	}

	private static bool IsLoaderClass(string entryName, byte[] bytes)
	{
		string text = entryName.ToLowerInvariant();
		if (text.EndsWith(".class") && text.Contains("loader"))
		{
			return true;
		}
		if (bytes.Length < 10)
		{
			return false;
		}
		string text2 = Encoding.Latin1.GetString(bytes);
		if (text2.Contains("defineClass"))
		{
			return true;
		}
		if (text2.Contains("URLClassLoader"))
		{
			return true;
		}
		if (text2.Contains("addURL") && text2.Contains("ClassLoader"))
		{
			return true;
		}
		return false;
	}

	private (TreeNode root, int suspiciousCount) BuildJarTreeNode(string path, Font treeFont)
	{
		Dictionary<string, string> dictionary = CollectSuspiciousClassMatches(path);
		Font nodeFont = new Font(treeFont, FontStyle.Bold);
		using ZipArchive zipArchive = ZipFile.OpenRead(path);
		TreeNode root = new TreeNode(Path.GetFileName(path))
		{
			ImageIndex = 0,
			SelectedImageIndex = 0
		};
		foreach (ZipArchiveEntry item in zipArchive.Entries.OrderBy((ZipArchiveEntry e) => e.FullName))
		{
			if (string.IsNullOrEmpty(item.Name))
			{
				continue;
			}
			string[] parts = item.FullName.Split('/');
			TreeNode treeNode = root;
			int i;
			for (i = 0; i < parts.Length - 1; i++)
			{
				TreeNode treeNode2 = treeNode.Nodes.Cast<TreeNode>().FirstOrDefault((TreeNode n) => n.Text == parts[i]);
				if (treeNode2 == null)
				{
					treeNode2 = new TreeNode(parts[i])
					{
						ImageIndex = 1,
						SelectedImageIndex = 1
					};
					treeNode.Nodes.Add(treeNode2);
				}
				treeNode = treeNode2;
			}
			byte[] array = null;
			try
			{
				using Stream stream = item.Open();
				using MemoryStream memoryStream = new MemoryStream();
				stream.CopyTo(memoryStream);
				array = memoryStream.ToArray();
			}
			catch
			{
			}
			string text = parts[^1];
			int num = (item.FullName.EndsWith(".class", StringComparison.OrdinalIgnoreCase) ? 2 : ((item.FullName.EndsWith(".json", StringComparison.OrdinalIgnoreCase) || item.FullName.EndsWith(".toml", StringComparison.OrdinalIgnoreCase) || item.FullName.EndsWith(".txt", StringComparison.OrdinalIgnoreCase) || item.FullName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase) || item.FullName.EndsWith(".properties", StringComparison.OrdinalIgnoreCase)) ? 3 : ((item.FullName.EndsWith(".png", StringComparison.OrdinalIgnoreCase) || item.FullName.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) || item.FullName.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase) || item.FullName.EndsWith(".gif", StringComparison.OrdinalIgnoreCase)) ? 4 : 5)));
			TreeNode treeNode3 = new TreeNode(text)
			{
				Name = item.FullName,
				ImageIndex = num,
				SelectedImageIndex = num
			};
			string value2;
			if (num == 2 && array != null && IsLoaderClass(item.FullName, array))
			{
				treeNode3.ForeColor = C.AccHov;
				treeNode3.NodeFont = nodeFont;
				treeNode3.ToolTipText = (dictionary.TryGetValue(item.FullName, out var value) ? value : "Возможный загрузчик классов (defineClass / URLClassLoader) - подозрительно, стоит проверить");
				treeNode3.Text = text;
			}
			else if (dictionary.TryGetValue(item.FullName, out value2))
			{
				treeNode3.ForeColor = C.Red;
				treeNode3.NodeFont = nodeFont;
				treeNode3.ToolTipText = value2;
				treeNode3.Text = text + "  ⚠ " + ShortSuspiciousLabel(value2);
			}
			if (array != null)
			{
				if (item.FullName.EndsWith(".json") || item.FullName.EndsWith(".toml") || item.FullName.EndsWith(".txt") || item.FullName.EndsWith(".mf") || item.FullName.EndsWith(".xml") || item.FullName.EndsWith(".cfg") || item.FullName.EndsWith(".properties"))
				{
					treeNode3.Tag = Encoding.UTF8.GetString(array);
				}
				else
				{
					treeNode3.Tag = array;
				}
			}
			treeNode.Nodes.Add(treeNode3);
		}
		foreach (string key in dictionary.Keys)
		{
			MarkFolderPath(key);
		}
		return (root: root, suspiciousCount: dictionary.Count);
		void MarkFolderPath(string entryPath)
		{
			string[] pathParts = entryPath.Replace('\\', '/').Split('/');
			TreeNode treeNode4 = root;
			int j;
			for (j = 0; j < pathParts.Length - 1; j++)
			{
				TreeNode treeNode5 = treeNode4.Nodes.Cast<TreeNode>().FirstOrDefault((TreeNode n) => n.Text == pathParts[j]);
				if (treeNode5 == null)
				{
					break;
				}
				if (treeNode5.ForeColor != C.Red)
				{
					treeNode5.ForeColor = Color.FromArgb(251, 146, 60);
				}
				treeNode4 = treeNode5;
			}
		}
	}

	private void LoadJarInViewer(string path, TreeView tree, RichTextBox output, Label? flagsLabel = null)
	{
		if (string.IsNullOrEmpty(path))
		{
			return;
		}
		if (!File.Exists(path))
		{
			output.Text = "Файл не найден:\n" + path;
			return;
		}
		tree.Nodes.Clear();
		output.Clear();
		if (flagsLabel != null)
		{
			flagsLabel.Text = "";
		}
		try
		{
			var (treeNode, num) = BuildJarTreeNode(path, tree.Font);
			tree.Nodes.Add(treeNode);
			treeNode.Expand();
			tree.TopNode = treeNode;
			if (flagsLabel != null)
			{
				flagsLabel.Text = ((num > 0) ? $"⚠ {num} inspect" : "");
			}
			using ZipArchive zipArchive = ZipFile.OpenRead(path);
			output.SelectionColor = C.T2;
			output.AppendText("Loaded: " + Path.GetFileName(path) + "\n");
			output.SelectionColor = C.T1;
			output.AppendText($"Entries: {zipArchive.Entries.Count}\n\n");
			if (num > 0)
			{
				Dictionary<string, string> dictionary = CollectSuspiciousClassMatches(path);
				output.SelectionColor = C.Red;
				output.AppendText($"⚠ Suspicious classes ({num}) - open red items in tree:\n");
				foreach (KeyValuePair<string, string> item in dictionary.OrderBy((KeyValuePair<string, string> k) => k.Key).Take(12))
				{
					output.SelectionColor = C.Red;
					output.AppendText("  • " + item.Key + "\n");
					output.SelectionColor = C.T2;
					output.AppendText("    " + item.Value + "\n");
				}
				if (dictionary.Count > 12)
				{
					output.SelectionColor = C.T2;
					output.AppendText($"  ... and {dictionary.Count - 12} more\n");
				}
				output.AppendText("\n");
			}
			output.SelectionColor = C.T2;
			output.AppendText("Выберите файл в дереве to view its content.\n");
			output.SelectionColor = C.Green;
			output.AppendText(".class → Fernflower  |  .json/.txt → text  |  .png → preview\n");
		}
		catch (Exception ex)
		{
			output.Text = "Ошибка чтения JAR:\n" + ex.Message;
		}
	}

	private void ShowClassContent(byte[] classBytes, string name, RichTextBox output)
	{
		output.Clear();
		output.SelectionColor = C.Accent;
		output.AppendText("── " + name + " ──\n\n");
		ClassFile classFile = ClassFileParser.Parse(classBytes);
		if (classFile != null)
		{
			string value = classFile.Major switch
			{
				52 => "Java 8", 
				53 => "Java 9", 
				54 => "Java 10", 
				55 => "Java 11", 
				56 => "Java 12", 
				57 => "Java 13", 
				58 => "Java 14", 
				59 => "Java 15", 
				60 => "Java 16", 
				61 => "Java 17", 
				62 => "Java 18", 
				63 => "Java 19", 
				64 => "Java 20", 
				65 => "Java 21", 
				_ => $"class v{classFile.Major}", 
			};
			output.SelectionColor = C.T2;
			output.AppendText($"// Version: {classFile.Major}.{classFile.Minor} ({value})\n\n");
			string[] array = ClassFileParser.Disassemble(classFile).Split('\n');
			foreach (string line in array)
			{
				string text = line.TrimStart();
				Color selectionColor = C.T1;
				if (text.StartsWith("//"))
				{
					selectionColor = C.T2;
				}
				else if (text.StartsWith("public") || text.StartsWith("private") || text.StartsWith("protected") || text.StartsWith("static") || text.StartsWith("final") || text.StartsWith("class"))
				{
					selectionColor = Color.FromArgb(86, 156, 214);
				}
				else if (text.StartsWith("L") && text.Contains(':') && !text.Contains(' '))
				{
					selectionColor = Color.FromArgb(220, 220, 100);
				}
				else if (text.Contains("invoke") || text.Contains("return"))
				{
					selectionColor = Color.FromArgb(197, 134, 192);
				}
				else if (text.Contains("getstatic") || text.Contains("putstatic") || text.Contains("getfield") || text.Contains("putfield"))
				{
					selectionColor = Color.FromArgb(156, 220, 254);
				}
				else if (text.StartsWith("new ") || text.Contains("ldc"))
				{
					selectionColor = Color.FromArgb(206, 145, 120);
				}
				else if (text.Contains("ifeq") || text.Contains("ifne") || text.Contains("goto") || text.Contains("if_"))
				{
					selectionColor = Color.FromArgb(86, 198, 156);
				}
				else if (char.IsDigit(text.FirstOrDefault()))
				{
					selectionColor = C.T2;
				}
				if (CheatStrings.Any((string s) => line.Contains(s, StringComparison.OrdinalIgnoreCase)))
				{
					selectionColor = C.Red;
				}
				output.SelectionColor = selectionColor;
				output.AppendText(line + "\n");
			}
		}
		else
		{
			output.SelectionColor = C.Orange;
			output.AppendText("// Could not parse class file - showing raw strings\n\n");
			output.SelectionColor = C.T1;
			string text2 = Encoding.Latin1.GetString(classBytes);
			output.AppendText((text2.Length > 10000) ? text2.Substring(0, 10000) : text2);
		}
		output.SelectionColor = C.T2;
		output.AppendText($"\n// Raw size: {classBytes.Length} bytes\n");
	}

	private void ShowTextContent(string content, string name, RichTextBox output)
	{
		output.Clear();
		bool flag = name.EndsWith(".json", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".toml", StringComparison.OrdinalIgnoreCase);
		bool flag2 = name.EndsWith(".xml", StringComparison.OrdinalIgnoreCase);
		if (flag || flag2)
		{
			string[] array = content.Split('\n');
			foreach (string line in array)
			{
				string text = line.TrimStart();
				Color selectionColor = C.T1;
				if (text.StartsWith("//") || text.StartsWith("#"))
				{
					selectionColor = C.T2;
				}
				else if (text.Contains('"'))
				{
					selectionColor = Color.FromArgb(206, 145, 120);
				}
				else if (text.Contains(':') && (flag || flag2))
				{
					selectionColor = Color.FromArgb(156, 220, 254);
				}
				if (CheatStrings.Any((string s) => line.Contains(s, StringComparison.OrdinalIgnoreCase)))
				{
					selectionColor = C.Red;
				}
				output.SelectionColor = selectionColor;
				output.AppendText(line + "\n");
			}
		}
		else
		{
			output.SelectionColor = C.T1;
			output.AppendText(content);
		}
	}

	private async void OpenBCV()
	{
		string path = AppDataDir();
		string bcvPath = Path.Combine(path, "bytecode-viewer.jar");
		bool flag = false;
		try
		{
			Process? process = Process.Start(new ProcessStartInfo
			{
				FileName = JavaExe(),
				Arguments = "-version",
				RedirectStandardError = true,
				UseShellExecute = false,
				CreateNoWindow = true
			});
			process?.WaitForExit(3000);
			flag = process != null && process.ExitCode == 0;
		}
		catch
		{
		}
		if (!flag)
		{
			flag = await EnsureJavaReadyAsync(delegate(string s)
			{
				SetPb(0, s);
			}).ConfigureAwait(continueOnCapturedContext: true);
		}
		if (!flag)
		{
			MessageBox.Show("Java не найдена.\nБез неё Байткод не запустится.", "Java Required", MessageBoxButtons.OK, MessageBoxIcon.Exclamation);
			return;
		}
		if (!File.Exists(bcvPath))
		{
			if (MessageBox.Show("Байткод not found.\nDownload it now? (~50 MB)", "Download BCV", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
			{
				return;
			}
			SetPb(0, "Downloading Байткод...");
			try
			{
				Http.DefaultRequestHeaders.Add("Accept", "application/vnd.github.v3+json");
				JsonDocument jsonDocument = JsonDocument.Parse(await Http.GetStringAsync("https://api.github.com/repos/Konloch/bytecode-viewer/releases/latest").ConfigureAwait(continueOnCapturedContext: false));
				string text = null;
				foreach (JsonElement item in jsonDocument.RootElement.GetProperty("assets").EnumerateArray())
				{
					if ((item.GetProperty("name").GetString() ?? "").EndsWith(".jar", StringComparison.OrdinalIgnoreCase))
					{
						text = item.GetProperty("browser_download_url").GetString();
						break;
					}
				}
				if (text == null)
				{
					MessageBox.Show("Could not find BCV jar in latest release.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Hand);
					SetPb(0, "");
					return;
				}
				using HttpResponseMessage response = await Http.GetAsync(text, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(continueOnCapturedContext: false);
				long total = response.Content.Headers.ContentLength.GetValueOrDefault();
				using FileStream fs = File.Create(bcvPath);
				using Stream stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(continueOnCapturedContext: false);
				byte[] buf = new byte[81920];
				long downloaded = 0L;
				while (true)
				{
					int num;
					int read = (num = await stream.ReadAsync(buf).ConfigureAwait(continueOnCapturedContext: false));
					if (num <= 0)
					{
						break;
					}
					await fs.WriteAsync(buf.AsMemory(0, read)).ConfigureAwait(continueOnCapturedContext: false);
					downloaded += read;
					if (total > 0)
					{
						SetPb((int)(downloaded * 100 / total), $"Downloading BCV... {downloaded / 1024 / 1024} MB");
					}
				}
				SetPb(100, "Downloaded!");
			}
			catch (Exception ex)
			{
				if (File.Exists(bcvPath))
				{
					File.Delete(bcvPath);
				}
				MessageBox.Show("Download failed:\n" + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Hand);
				SetPb(0, "");
				return;
			}
		}
		string text2 = "-jar \"" + bcvPath + "\"";
		string pathInBox = "";
		if (base.InvokeRequired)
		{
			Invoke(() => pathInBox = _pathBox.Box.Text.Trim());
		}
		else
		{
			pathInBox = _pathBox.Box.Text.Trim();
		}
		if (File.Exists(pathInBox) && pathInBox.EndsWith(".jar", StringComparison.OrdinalIgnoreCase))
		{
			text2 = text2 + " \"" + pathInBox + "\"";
		}
		try
		{
			Process.Start(new ProcessStartInfo
			{
				FileName = JavaExe(),
				Arguments = text2,
				UseShellExecute = false
			});
		}
		catch (Exception ex2)
		{
			MessageBox.Show("Failed to launch BCV:\n" + ex2.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Hand);
		}
		SetPb(0, "");
	}

	private void ClearOutput()
	{
		if (base.InvokeRequired)
		{
			Invoke(ClearOutput);
			return;
		}
		_out.Clear();
		_out.Visible = false;
		_links.Clear();
		_resultsLv.Items.Clear();
		_resultSections.Clear();
		ResetFilters();
		_resultsLv.Visible = false;
		_report.Enabled = false;
		ShowHint("Перетащите папку, JAR или EXE", "Или нажмите здесь, чтобы выбрать папку в Проводнике");
		SetStat(_lV, 0);
		SetStat(_lU, 0);
		SetStat(_lC, 0);
		SetStat(_lB, 0);
		SetPb(0, _offline ? "Без сетевых запросов" : "Готово к проверке");
	}

	private void Append(string text, Color color)
	{
		if (base.InvokeRequired)
		{
			Invoke(delegate
			{
				Append(text, color);
			});
		}
		else
		{
			_out.Visible = true;
			_out.SelectionColor = color;
			_out.AppendText(text);
			_out.ScrollToCaret();
		}
	}

	private void AppendHdr(string text)
	{
		if (base.InvokeRequired)
		{
			Invoke(delegate
			{
				AppendHdr(text);
			});
			return;
		}
		_out.SelectionColor = C.T2;
		_out.SelectionFont = new Font("Consolas", 9f);
		_out.AppendText("\n  ─── " + text + " ───\n\n");
		_out.SelectionFont = new Font("Consolas", 10f);
	}

	private void AppendLink(string text, string folder)
	{
		if (base.InvokeRequired)
		{
			Invoke(delegate
			{
				AppendLink(text, folder);
			});
			return;
		}
		int textLength = _out.TextLength;
		_out.SelectionColor = C.Accent;
		_out.AppendText(text);
		_links.Add((textLength, _out.TextLength, folder));
		_out.ScrollToCaret();
	}

	private void OnOutputClick(object? sender, MouseEventArgs e)
	{
		int charIndexFromPosition = _out.GetCharIndexFromPosition(e.Location);
		foreach (var (num, num2, arguments) in _links)
		{
			if (charIndexFromPosition >= num && charIndexFromPosition < num2)
			{
				try
				{
					Process.Start("explorer.exe", arguments);
					break;
				}
				catch
				{
					break;
				}
			}
		}
	}

	private void SetStat(Label lbl, int val)
	{
		if (base.InvokeRequired)
		{
			Invoke(delegate
			{
				SetStat(lbl, val);
			});
		}
		else
		{
			lbl.Text = val.ToString();
		}
	}

	private void SetBtns(bool on)
	{
		if (base.InvokeRequired)
		{
			Invoke(delegate
			{
				SetBtns(on);
			});
			return;
		}
		_btnPC.Enabled = _btnBrowse.Enabled = _pathBox.Enabled = on && !_onlyLoadedMods;
		_btnClear.Enabled = _onlineMode.Enabled = _localMode.Enabled = _search.Enabled = on;
		_report.Enabled = on && _resultSections.Count > 0;
		_btnScan.Enabled = true;
		_btnScan.Text = on ? (_onlyLoadedMods ? "Загруженные" : "Проверить") : "Отменить";
		_btnScan.Symbol = on ? "\uE768" : "\uE71A";
		_btnScan.Primary = on;
		_btnScan.ForeColor = on ? C.Bg : C.Red;
		_btnScan.Hover = C.NavHover;
	}

	private void SetPb(int val, string text)
	{
		if (base.InvokeRequired)
		{
			Invoke(delegate
			{
				SetPb(val, text);
			});
		}
		else
		{
			_pb.Value = Math.Clamp(val, 0, 100);
			_pb.Invalidate();
			_pbLbl.Text = text;
		}
	}

	private void OpenInOriginalityCheck(string jarPath)
	{
		_showCompareAction?.Invoke();
		_runCompare?.Invoke(jarPath);
	}

	private Panel BuildComparePanel()
	{
		Backdrop backdrop = new Backdrop
		{
			Dock = DockStyle.Fill,
			BackColor = C.Bg,
			Padding = new Padding(28, 0, 28, 24)
		};
		string jarPath = "";
		string refPath = "";
		bool busy = false;
		CardPanel cardPanel = new CardPanel
		{
			Height = 56,
			Dock = DockStyle.Top
		};
		FlatBtn btnOpen = new FlatBtn("Открыть JAR", C.Input, C.T1, C.NavHover)
		{
			Size = new Size(110, 34),
			Location = new Point(12, 11)
		};
		FlatBtn btnCheck = new FlatBtn("Проверить", C.Input, C.T1, C.NavHover)
		{
			Size = new Size(104, 34),
			Location = new Point(130, 11),
			Enabled = false
		};
		FlatBtn btnBcv = new FlatBtn("Оба в байткоде", C.Input, C.T1, C.NavHover)
		{
			Size = new Size(126, 34),
			Location = new Point(242, 11),
			Enabled = false
		};
		Label lblJar = new Label
		{
			Text = "Файл не выбран",
			ForeColor = C.T2,
			Font = new Font("Segoe UI", 9f),
			AutoSize = false,
			Location = new Point(380, 0),
			Size = new Size(420, 56),
			TextAlign = ContentAlignment.MiddleLeft
		};
		Label lblStatus = new Label
		{
			Dock = DockStyle.Right,
			Width = 460,
			ForeColor = C.T2,
			Font = new Font("Segoe UI", 8.5f),
			TextAlign = ContentAlignment.MiddleRight,
			Padding = new Padding(0, 0, 14, 0),
			Text = "Перетащите файл .jar в окно"
		};
		cardPanel.Controls.Add(lblStatus);
		cardPanel.Controls.Add(btnOpen);
		cardPanel.Controls.Add(btnCheck);
		cardPanel.Controls.Add(btnBcv);
		cardPanel.Controls.Add(lblJar);
		lblJar.AutoEllipsis = true;
		cardPanel.Resize += (_, _) =>
		{
			lblStatus.Width = Math.Clamp(cardPanel.Width - Px(510), Px(190), Px(340));
			lblJar.Width = Math.Max(0, cardPanel.Width - lblStatus.Width - lblJar.Left - Px(8));
		};
		Panel value = new Panel
		{
			Height = 12,
			Dock = DockStyle.Top,
			BackColor = Color.Transparent
		};
		RichTextBox report = new RichTextBox
		{
			BackColor = C.CodeBg,
			ForeColor = C.T1,
			Font = new Font("Consolas", 10f),
			ReadOnly = true,
			BorderStyle = BorderStyle.None,
			WordWrap = false,
			AllowDrop = true
		};
		CardPanel cardPanel2 = new CardPanel
		{
			Dock = DockStyle.Fill,
			Fill = C.CodeBg,
			Padding = new Padding(12, 10, 12, 10)
		};
		GlowScrollAttach.AttachText(cardPanel2, report);
		backdrop.Controls.Add(cardPanel2);
		backdrop.Controls.Add(value);
		backdrop.Controls.Add(cardPanel);
		btnOpen.Click += delegate
		{
			using OpenFileDialog openFileDialog = new OpenFileDialog
			{
				Filter = "Java archive (*.jar;*.zip)|*.jar;*.zip|All files (*.*)|*.*"
			};
			if (openFileDialog.ShowDialog() == DialogResult.OK)
			{
				SetJar(openFileDialog.FileName);
			}
		};
		btnCheck.Click += async delegate
		{
			await RunAsync();
		};
		btnBcv.Click += delegate
		{
			if (File.Exists(jarPath))
			{
				OpenInBytecodeViewer(jarPath);
			}
			if (File.Exists(refPath))
			{
				OpenInBytecodeViewer(refPath);
			}
		};
		WireDrop(report);
		WireDrop(cardPanel2);
		WireDrop(backdrop);
		_runCompare = async delegate(string p)
		{
			SetJar(p);
			await RunAsync();
		};
		return backdrop;
		void Render(List<Seg> segs)
		{
			report.Clear();
			foreach (Seg seg in segs)
			{
				report.SelectionColor = seg.Color;
				report.SelectionFont = (seg.Bold ? CmpFontBold : CmpFont);
				report.AppendText(seg.Text);
			}
			report.SelectionStart = 0;
			report.ScrollToCaret();
		}
		async Task RunAsync()
		{
			if (busy || !File.Exists(jarPath))
			{
				return;
			}
			busy = true;
			btnCheck.Enabled = false;
			btnOpen.Enabled = false;
			btnBcv.Enabled = false;
			report.Clear();
			try
			{
				(List<Seg>, string) obj = await Task.Run(() => CompareWithOriginalAsync(jarPath, SetStatus));
				List<Seg> item = obj.Item1;
				string item2 = obj.Item2;
				refPath = item2 ?? "";
				Render(item);
				btnBcv.Enabled = File.Exists(refPath);
			}
			catch (Exception ex)
			{
				Render(new List<Seg>
				{
					new Seg
					{
						Text = "Ошибка сверки: " + ex.Message + "\n",
						Color = C.Red
					}
				});
				SetStatus("Ошибка");
			}
			finally
			{
				busy = false;
				btnCheck.Enabled = File.Exists(jarPath);
				btnOpen.Enabled = true;
			}
		}
		void SetJar(string p)
		{
			jarPath = p;
			lblJar.Text = (string.IsNullOrEmpty(p) ? "Файл не выбран" : Path.GetFileName(p));
			lblJar.ForeColor = (string.IsNullOrEmpty(p) ? C.T2 : C.T1);
			btnCheck.Enabled = File.Exists(p) && !busy;
			btnBcv.Enabled = false;
			refPath = "";
		}
		void SetStatus(string s)
		{
			SetLabelText(lblStatus, s);
		}
		void WireDrop(Control c)
		{
			c.AllowDrop = true;
			c.DragEnter += delegate(object? _, DragEventArgs e)
			{
				IDataObject? data = e.Data;
				if (data != null && data.GetDataPresent(DataFormats.FileDrop))
				{
					e.Effect = DragDropEffects.Copy;
				}
			};
			c.DragDrop += async delegate(object? _, DragEventArgs e)
			{
				if (e.Data?.GetData(DataFormats.FileDrop) is string[] array && array.Length != 0)
				{
					SetJar(array[0]);
					await RunAsync();
				}
			};
		}
	}

	private async Task<(List<Seg> Report, string? RefPath)> CompareWithOriginalAsync(string jarPath, Action<string> status)
	{
		List<Seg> r = new List<Seg>();
		FileInfo local = new FileInfo(jarPath);
		string text = Sha1(jarPath);
		ModMeta meta = ReadModMeta(jarPath);
		W("Файл:      " + local.Name + "\n", C.T1);
		W($"Размер:    {local.Length:N0} байт ({local.Length / 1024} KB)\n", C.T2);
		W("SHA-1:     " + text + "\n", C.T2);
		W("Мод:       " + meta.Display + ((meta.Version != null) ? ("  версия " + meta.Version) : "") + ((meta.Loader != null) ? ("  [" + meta.Loader + "]") : "") + ((meta.GameVersion != null) ? ("  MC " + meta.GameVersion) : "") + "\n", C.T2);
		status("Проверяю хеш в Modrinth...");
		string text2 = await ModrinthByHash(text).ConfigureAwait(continueOnCapturedContext: false);
		if (text2 != null)
		{
			Head("✅ ОРИГИНАЛ", C.Green);
			W("Файл байт-в-байт совпадает с " + text2 + "\n", C.Green);
			W("Ни одного изменённого байта - подмены нет.\n", C.T2);
			status("Оригинал");
			return (Report: r, RefPath: null);
		}
		W("\nПо хешу в Modrinth не найден - ищу оригинал по названию.\n", C.T2);
		status("Ищу проект на Modrinth...");
		string query = meta.Name ?? meta.Id ?? Path.GetFileNameWithoutExtension(jarPath);
		(string, string)? tuple = await ModrinthFindProject(query, meta).ConfigureAwait(continueOnCapturedContext: false);
		if (!tuple.HasValue)
		{
			Head("❓ ЭТАЛОН НЕ НАЙДЕН", C.Orange);
			W("На Modrinth нет проекта, похожего на «" + query + "».\n", C.T1);
			W("Сверить не с чем: либо мод не с Modrinth (CurseForge / приватный),\nлибо название внутри jar изменено. Смотри его в Байткод вручную.\n", C.T2);
			status("Оригинал не найден");
			return (Report: r, RefPath: null);
		}
		W($"Проект:    {tuple.Value.Item2}  (modrinth.com/mod/{tuple.Value.Item1})\n", C.T1);
		status("Подбираю версию...");
		(string Url, string FileName, string Sha1, long Size, string VersionNumber, bool Exact)? ver = await ModrinthPickVersion(tuple.Value.Item1, meta, local.Name).ConfigureAwait(continueOnCapturedContext: false);
		if (!ver.HasValue)
		{
			Head("❓ ВЕРСИЯ НЕ НАЙДЕНА", C.Orange);
			W($"У проекта нет версии под {meta.GameVersion ?? "эту MC"} / {meta.Loader ?? "этот лоадер"}.\n", C.T1);
			W("Возможно мод собран под версию, которой у автора не было.\n", C.T2);
			status("Версия не найдена");
			return (Report: r, RefPath: null);
		}
		W($"Эталон:    {ver.Value.FileName}  ({ver.Value.Size:N0} байт, версия {ver.Value.VersionNumber})\n", C.T1);
		bool exactVersion = ver.Value.Exact;
		if (!exactVersion)
		{
			W("⚠ Версии «" + (meta.Version ?? "?") + "» на Modrinth нет - сверяю с ближайшей. Различия ниже могут быть просто разницей версий.\n", C.Orange);
		}
		status("Качаю эталон " + ver.Value.FileName + "...");
		string refFile;
		try
		{
			refFile = await DownloadReference(ver.Value.Url, ver.Value.Sha1, ver.Value.FileName, status).ConfigureAwait(continueOnCapturedContext: false);
		}
		catch (Exception ex)
		{
			Head("⚠ НЕ СКАЧАЛСЯ ЭТАЛОН", C.Orange);
			W("Modrinth не отдал файл: " + ex.Message + "\n", C.T1);
			status("Ошибка загрузки эталона");
			return (Report: r, RefPath: null);
		}
		status("Сравниваю...");
		FileInfo fileInfo = new FileInfo(refFile);
		long num = local.Length - fileInfo.Length;
		Head("РАЗМЕР", C.Title);
		W($"  твой:    {local.Length:N0} байт\n", C.T1);
		W($"  оригинал:{fileInfo.Length,10:N0} байт\n", C.T1);
		W($"  разница: {((num >= 0) ? "+" : "")}{num:N0} байт ({((fileInfo.Length > 0) ? ((double)num * 100.0 / (double)fileInfo.Length) : 0.0):+0.00;-0.00;0} %)\n", (num == 0L) ? C.Green : C.Orange);
		Dictionary<string, JarEntry> a = ReadJarIndex(jarPath);
		Dictionary<string, JarEntry> b = ReadJarIndex(refFile);
		List<string> list = (from k in a.Keys
			where !b.ContainsKey(k)
			orderby k
			select k).ToList();
		List<string> list2 = (from k in b.Keys
			where !a.ContainsKey(k)
			orderby k
			select k).ToList();
		List<string> list3 = (from k in a.Keys
			where b.ContainsKey(k) && a[k].Sha1 != b[k].Sha1
			orderby k
			select k).ToList();
		int num2 = a.Count - list.Count - list3.Count;
		int num3 = list.Count(IsClass);
		int num4 = list2.Count(IsClass);
		int num5 = list3.Count(IsClass);
		Head("ДЕРЕВО ФАЙЛОВ", C.Title);
		W($"  записей у тебя:     {a.Count}\n", C.T1);
		W($"  записей в оригинале:{b.Count,5}\n", C.T1);
		W($"  совпадают побайтно: {num2}\n", (num2 == a.Count) ? C.Green : C.T1);
		W($"  добавлено:          {list.Count}  (классов: {num3})\n", (list.Count == 0) ? C.Green : C.Red);
		W($"  удалено:            {list2.Count}  (классов: {num4})\n", (list2.Count == 0) ? C.Green : C.Orange);
		W($"  изменено:           {list3.Count}  (классов: {num5})\n", (list3.Count == 0) ? C.Green : C.Red);
		Dump("ЕСТЬ У ТЕБЯ, НЕТ В ОРИГИНАЛЕ", list, C.Red, withHex: false);
		Dump("ИЗМЕНЁННЫЕ ФАЙЛЫ", list3, C.Orange, withHex: true);
		Dump("ЕСТЬ В ОРИГИНАЛЕ, НЕТ У ТЕБЯ", list2, C.T2, withHex: false);
		bool flag = num3 > 0 || num5 > 0 || num4 > 0;
		if (list.Count == 0 && list2.Count == 0 && list3.Count == 0)
		{
			Head("✅ СОДЕРЖИМОЕ СОВПАДАЕТ", C.Green);
			W("Все записи совпали побайтно, отличается только упаковка архива\n(время файлов / порядок / уровень сжатия). Так бывает после\nпереупаковки лаунчером - код не трогали.\n", C.T1);
			status("Содержимое совпадает");
		}
		else if (flag && !exactVersion)
		{
			Head("❓ ВЫВОД СДЕЛАТЬ НЕЛЬЗЯ", C.Orange);
			W($"Сравнение шло с версией {ver.Value.VersionNumber}, а у игрока {meta.Version ?? "?"}.\n" + "Разные версии мода отличаются сотнями классов - это НЕ признак чита.\nНужна ровно та же версия: поищи её на Modrinth/CurseForge и сверь вручную.\n", C.T1);
			status("Версии разные - вывод не делать");
		}
		else if (flag)
		{
			Head("\ud83d\udea9 КОД ИЗМЕНЁН", C.Red);
			W($"В jar {num3} лишних, {num5} изменённых и {num4} удалённых классов\nотносительно оригинала той же версии ({ver.Value.VersionNumber}) с Modrinth.\n" + "Для честного мода это ненормально.\nСмотри лишние/изменённые классы в Байткод - там и будет чит.\n", C.T1);
			status("Код изменён");
		}
		else
		{
			Head("⚠ ОТЛИЧИЯ В РЕСУРСАХ", C.Orange);
			W("Классы совпадают, отличаются только ресурсы (текстуры, конфиги, META-INF).\nОбычно это пересборка/переподпись, но глянуть список выше стоит.\n", C.T1);
			status("Отличия в ресурсах");
		}
		W("\nЭталон сохранён: " + refFile + "\n", C.T2);
		return (Report: r, RefPath: refFile);
		void Dump(string title, List<string> list4, Color color, bool withHex)
		{
			if (list4.Count == 0)
			{
				return;
			}
			Head(title + $" ({list4.Count})", color);
			int num6 = 0;
			foreach (string item in list4.OrderByDescending(IsClass).ThenBy((string n) => n))
			{
				if (num6++ >= 200)
				{
					W($"  ... и ещё {list4.Count - 200}\n", C.T2);
					break;
				}
				JarEntry value;
				JarEntry value2;
				JarEntry value3;
				JarEntry value4;
				string text3 = ((a.TryGetValue(item, out value) && b.TryGetValue(item, out value2)) ? $"  {value.Size:N0} ↔ {value2.Size:N0} байт" : (a.TryGetValue(item, out value3) ? $"  {value3.Size:N0} байт" : (b.TryGetValue(item, out value4) ? $"  {value4.Size:N0} байт" : "")));
				W("  " + item + text3, color);
				if (withHex)
				{
					long num7 = FirstDiffOffset(jarPath, refFile, item);
					if (num7 >= 0)
					{
						W($"   первое отличие: 0x{num7:X}", C.T2);
					}
				}
				W("\n", color);
			}
		}
		void Head(string t, Color c)
		{
			W("\n" + t + "\n", c, bold: true);
		}
		static bool IsClass(string n)
		{
			return n.EndsWith(".class", StringComparison.OrdinalIgnoreCase);
		}
		void W(string t, Color c, bool bold = false)
		{
			r.Add(new Seg
			{
				Text = t,
				Color = c,
				Bold = bold
			});
		}
	}

	private static ModMeta ReadModMeta(string jarPath)
	{
		ModMeta modMeta = new ModMeta();
		try
		{
			using ZipArchive zipArchive = ZipFile.OpenRead(jarPath);
			ZipArchiveEntry entry = zipArchive.GetEntry("fabric.mod.json");
			if (entry != null)
			{
				modMeta.Loader = "fabric";
				using JsonDocument jsonDocument = JsonDocument.Parse(ReadEntryText(entry));
				JsonElement rootElement = jsonDocument.RootElement;
				if (rootElement.TryGetProperty("id", out var value))
				{
					modMeta.Id = value.GetString();
				}
				if (rootElement.TryGetProperty("name", out var value2))
				{
					modMeta.Name = value2.GetString();
				}
				if (rootElement.TryGetProperty("version", out var value3))
				{
					modMeta.Version = value3.GetString();
				}
				if (rootElement.TryGetProperty("depends", out var value4) && value4.ValueKind == JsonValueKind.Object && value4.TryGetProperty("minecraft", out var value5))
				{
					modMeta.GameVersion = ExtractGameVersion(value5.ToString());
				}
				return Finish(modMeta, jarPath);
			}
			ZipArchiveEntry entry2 = zipArchive.GetEntry("quilt.mod.json");
			if (entry2 != null)
			{
				modMeta.Loader = "quilt";
				using JsonDocument jsonDocument2 = JsonDocument.Parse(ReadEntryText(entry2));
				if (jsonDocument2.RootElement.TryGetProperty("quilt_loader", out var value6))
				{
					if (value6.TryGetProperty("id", out var value7))
					{
						modMeta.Id = value7.GetString();
					}
					if (value6.TryGetProperty("version", out var value8))
					{
						modMeta.Version = value8.GetString();
					}
					if (value6.TryGetProperty("metadata", out var value9) && value9.TryGetProperty("name", out var value10))
					{
						modMeta.Name = value10.GetString();
					}
				}
				return Finish(modMeta, jarPath);
			}
			ZipArchiveEntry zipArchiveEntry = zipArchive.GetEntry("META-INF/neoforge.mods.toml") ?? zipArchive.GetEntry("META-INF/mods.toml");
			if (zipArchiveEntry != null)
			{
				modMeta.Loader = (zipArchiveEntry.FullName.Contains("neoforge") ? "neoforge" : "forge");
				string text = ReadEntryText(zipArchiveEntry);
				modMeta.Id = TomlValue(text, "modId");
				modMeta.Name = TomlValue(text, "displayName");
				modMeta.Version = TomlValue(text, "version");
				Match match = Regex.Match(text, "modId\\s*=\\s*\"minecraft\"[\\s\\S]{0,200}?versionRange\\s*=\\s*\"([^\"]+)\"", RegexOptions.IgnoreCase);
				if (match.Success)
				{
					modMeta.GameVersion = ExtractGameVersion(match.Groups[1].Value);
				}
				return Finish(modMeta, jarPath);
			}
		}
		catch
		{
		}
		return Finish(modMeta, jarPath);
	}

	private static ModMeta Finish(ModMeta m, string jarPath)
	{
		string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(jarPath);
		m.GameVersion = ExtractGameVersion(fileNameWithoutExtension) ?? ExtractGameVersion(m.Version ?? "") ?? m.GameVersion;
		if (m.Version == null)
		{
			Match match = Regex.Match(fileNameWithoutExtension, "[-_](\\d+\\.\\d+[\\w.\\-+]*)$");
			if (match.Success)
			{
				m.Version = match.Groups[1].Value;
			}
		}
		if (m.Name == null && m.Id == null)
		{
			m.Name = Regex.Replace(fileNameWithoutExtension, "[-_](fabric|forge|neoforge|quilt|mc)?[-_]?\\d.*$", "", RegexOptions.IgnoreCase).Replace('-', ' ').Replace('_', ' ')
				.Trim();
		}
		if (m.Loader == null)
		{
			string text = fileNameWithoutExtension.ToLowerInvariant();
			if (text.Contains("neoforge"))
			{
				m.Loader = "neoforge";
			}
			else if (text.Contains("fabric"))
			{
				m.Loader = "fabric";
			}
			else if (text.Contains("quilt"))
			{
				m.Loader = "quilt";
			}
			else if (text.Contains("forge"))
			{
				m.Loader = "forge";
			}
		}
		return m;
	}

	private static string ReadEntryText(ZipArchiveEntry e)
	{
		using Stream stream = e.Open();
		using StreamReader streamReader = new StreamReader(stream, Encoding.UTF8);
		return streamReader.ReadToEnd();
	}

	private static string? TomlValue(string text, string key)
	{
		Match match = Regex.Match(text, key + "\\s*=\\s*\"([^\"]*)\"", RegexOptions.IgnoreCase);
		if (!match.Success || match.Groups[1].Value.Length <= 0)
		{
			return null;
		}
		return match.Groups[1].Value;
	}

	private static string? ExtractGameVersion(string s)
	{
		if (string.IsNullOrEmpty(s))
		{
			return null;
		}
		Match match = Regex.Match(s, "mc[-_ ]?(1\\.\\d{1,2}(\\.\\d{1,2})?)", RegexOptions.IgnoreCase);
		if (match.Success)
		{
			return match.Groups[1].Value;
		}
		MatchCollection matchCollection = Regex.Matches(s, "1\\.\\d{1,2}(\\.\\d{1,2})?");
		if (matchCollection.Count <= 0)
		{
			return null;
		}
		return matchCollection[matchCollection.Count - 1].Value;
	}

	private static async Task<string?> ModrinthByHash(string sha1)
	{
		_ = 2;
		try
		{
			using HttpResponseMessage resp = await Http.GetAsync("https://api.modrinth.com/v2/version_file/" + sha1 + "?algorithm=sha1").ConfigureAwait(continueOnCapturedContext: false);
			if (!resp.IsSuccessStatusCode)
			{
				return null;
			}
			using JsonDocument doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync().ConfigureAwait(continueOnCapturedContext: false));
			JsonElement rootElement = doc.RootElement;
			JsonElement value;
			string name = (rootElement.TryGetProperty("name", out value) ? value.GetString() : null);
			JsonElement value2;
			string num = (rootElement.TryGetProperty("version_number", out value2) ? value2.GetString() : null);
			JsonElement value3;
			string text = (rootElement.TryGetProperty("project_id", out value3) ? value3.GetString() : null);
			string text2 = ((text == null) ? null : (await ModrinthProjectTitle(text).ConfigureAwait(continueOnCapturedContext: false)));
			return ((text2 ?? name ?? "Modrinth") + " " + num).Trim();
		}
		catch
		{
			return null;
		}
	}

	private static async Task<string?> ModrinthProjectTitle(string idOrSlug)
	{
		_ = 1;
		try
		{
			using HttpResponseMessage resp = await Http.GetAsync("https://api.modrinth.com/v2/project/" + idOrSlug).ConfigureAwait(continueOnCapturedContext: false);
			if (!resp.IsSuccessStatusCode)
			{
				return null;
			}
			using JsonDocument jsonDocument = JsonDocument.Parse(await resp.Content.ReadAsStringAsync().ConfigureAwait(continueOnCapturedContext: false));
			JsonElement value;
			return jsonDocument.RootElement.TryGetProperty("title", out value) ? value.GetString() : null;
		}
		catch
		{
			return null;
		}
	}

	private static string Norm(string s)
	{
		return Regex.Replace(s.ToLowerInvariant(), "[^a-z0-9]", "");
	}

	private static async Task<(string Slug, string Title)?> ModrinthFindProject(string query, ModMeta meta)
	{
		_ = 1;
		try
		{
			string requestUri = "https://api.modrinth.com/v2/search?limit=10&facets=" + Uri.EscapeDataString("[[\"project_type:mod\"]]") + "&query=" + Uri.EscapeDataString(query);
			using HttpResponseMessage resp = await Http.GetAsync(requestUri).ConfigureAwait(continueOnCapturedContext: false);
			if (!resp.IsSuccessStatusCode)
			{
				return null;
			}
			using JsonDocument jsonDocument = JsonDocument.Parse(await resp.Content.ReadAsStringAsync().ConfigureAwait(continueOnCapturedContext: false));
			if (!jsonDocument.RootElement.TryGetProperty("hits", out var value) || value.GetArrayLength() == 0)
			{
				return null;
			}
			string[] source = new string[3]
			{
				Norm(meta.Id ?? ""),
				Norm(meta.Name ?? ""),
				Norm(query)
			};
			(string, string)? tuple = null;
			int num = -1;
			foreach (JsonElement item in value.EnumerateArray())
			{
				JsonElement value2;
				string text = (item.TryGetProperty("slug", out value2) ? (value2.GetString() ?? "") : "");
				JsonElement value3;
				string text2 = (item.TryGetProperty("title", out value3) ? (value3.GetString() ?? "") : "");
				if (text.Length == 0)
				{
					continue;
				}
				int num2 = 0;
				foreach (string item2 in source.Where((string w) => w.Length >= 3))
				{
					if (Norm(text) == item2 || Norm(text2) == item2)
					{
						num2 = Math.Max(num2, 100);
					}
					else if (Norm(text).StartsWith(item2) || Norm(text2).StartsWith(item2))
					{
						num2 = Math.Max(num2, 60);
					}
					else if (Norm(text).Contains(item2) || Norm(text2).Contains(item2) || item2.Contains(Norm(text)))
					{
						num2 = Math.Max(num2, 30);
					}
				}
				if (num2 > num)
				{
					num = num2;
					tuple = (text, text2);
				}
			}
			return (num >= 30) ? tuple : (((string, string)?)null);
		}
		catch
		{
			return null;
		}
	}

	private static async Task<(string Url, string FileName, string Sha1, long Size, string VersionNumber, bool Exact)?> ModrinthPickVersion(string slug, ModMeta meta, string localFileName)
	{
		string text = "https://api.modrinth.com/v2/project/" + Uri.EscapeDataString(slug) + "/version";
		List<string> list = new List<string>();
		if (meta.Loader != null)
		{
			list.Add(text + "?loaders=" + Json(meta.Loader));
		}
		list.Add(text);
		string localVer = meta.Version ?? "";
		string localBase = Path.GetFileNameWithoutExtension(localFileName);
		(string Url, string FileName, string Sha1, long Size, string VersionNumber, bool Exact)? fallback = null;
		foreach (string item5 in list)
		{
			try
			{
				using HttpResponseMessage resp = await Http.GetAsync(item5).ConfigureAwait(continueOnCapturedContext: false);
				if (!resp.IsSuccessStatusCode)
				{
					continue;
				}
				using (JsonDocument jsonDocument = JsonDocument.Parse(await resp.Content.ReadAsStringAsync().ConfigureAwait(continueOnCapturedContext: false)))
				{
					if (jsonDocument.RootElement.ValueKind != JsonValueKind.Array || jsonDocument.RootElement.GetArrayLength() == 0)
					{
						goto end_IL_021e;
					}
					JsonElement jsonElement = default(JsonElement);
					int num = -1;
					JsonElement value11;
					foreach (JsonElement item6 in jsonDocument.RootElement.EnumerateArray())
					{
						JsonElement value;
						string text2 = (item6.TryGetProperty("version_number", out value) ? (value.GetString() ?? "") : "");
						JsonElement value2;
						JsonElement jsonElement2 = ((item6.TryGetProperty("files", out value2) && value2.ValueKind == JsonValueKind.Array) ? value2 : default(JsonElement));
						int num2 = 0;
						if (jsonElement2.ValueKind == JsonValueKind.Array && jsonElement2.EnumerateArray().Any((JsonElement f) => f.TryGetProperty("filename", out value11) && (string.Equals(value11.GetString(), localFileName, StringComparison.OrdinalIgnoreCase) || string.Equals(Path.GetFileNameWithoutExtension(value11.GetString() ?? ""), localBase, StringComparison.OrdinalIgnoreCase))))
						{
							num2 = 100;
						}
						else if (localVer.Length > 0 && text2.Length > 0)
						{
							if (string.Equals(text2, localVer, StringComparison.OrdinalIgnoreCase))
							{
								num2 = 95;
							}
							else if (text2.Contains(localVer, StringComparison.OrdinalIgnoreCase) || localVer.Contains(text2, StringComparison.OrdinalIgnoreCase))
							{
								num2 = 85;
							}
						}
						if (num2 == 0)
						{
							JsonElement value3;
							bool num3 = meta.Loader == null || (item6.TryGetProperty("loaders", out value3) && value3.EnumerateArray().Any((JsonElement l) => string.Equals(l.GetString(), meta.Loader, StringComparison.OrdinalIgnoreCase)));
							JsonElement value4;
							bool flag = meta.GameVersion == null || (item6.TryGetProperty("game_versions", out value4) && value4.EnumerateArray().Any((JsonElement g) => g.GetString() == meta.GameVersion));
							num2 = ((!(num3 && flag)) ? 1 : 10);
						}
						if (num2 > num)
						{
							num = num2;
							jsonElement = item6;
						}
						if (num == 100)
						{
							break;
						}
					}
					if (jsonElement.ValueKind != JsonValueKind.Object || !jsonElement.TryGetProperty("files", out var value5) || value5.GetArrayLength() == 0)
					{
						goto end_IL_021e;
					}
					JsonElement jsonElement3 = value5.EnumerateArray().FirstOrDefault((JsonElement f) => f.TryGetProperty("primary", out value11) && value11.ValueKind == JsonValueKind.True);
					if (jsonElement3.ValueKind != JsonValueKind.Object)
					{
						jsonElement3 = value5[0];
					}
					string text3 = jsonElement3.GetProperty("url").GetString() ?? "";
					string item = jsonElement3.GetProperty("filename").GetString() ?? "reference.jar";
					JsonElement value6;
					long item2 = (jsonElement3.TryGetProperty("size", out value6) ? value6.GetInt64() : 0);
					JsonElement value7;
					JsonElement value8;
					string item3 = ((jsonElement3.TryGetProperty("hashes", out value7) && value7.TryGetProperty("sha1", out value8)) ? (value8.GetString() ?? "") : "");
					JsonElement value9;
					string item4 = (jsonElement.TryGetProperty("version_number", out value9) ? (value9.GetString() ?? "") : "");
					if (text3.Length == 0)
					{
						goto end_IL_021e;
					}
					(string, string, string, long, string, bool) tuple = (text3, item, item3, item2, item4, num >= 85);
					if (tuple.Item6)
					{
						return tuple;
					}
					fallback.GetValueOrDefault();
					if (!fallback.HasValue)
					{
						(string, string, string, long, string, bool) value10 = tuple;
						fallback = value10;
					}
					goto end_IL_0189;
					end_IL_021e:;
				}
				end_IL_0189:;
			}
			catch
			{
			}
		}
		return fallback;
		static string Json(string v)
		{
			return Uri.EscapeDataString("[\"" + v + "\"]");
		}
	}

	private static async Task<string> DownloadReference(string url, string sha1, string fileName, Action<string> status)
	{
		Directory.CreateDirectory(RefCacheDir);
		string text = string.Join("_", fileName.Split(Path.GetInvalidFileNameChars()));
		string dest = Path.Combine(RefCacheDir, ((sha1.Length >= 8) ? (sha1.Substring(0, 8) + "_") : "") + text);
		if (File.Exists(dest) && (sha1.Length == 0 || Sha1(dest).Equals(sha1, StringComparison.OrdinalIgnoreCase)))
		{
			return dest;
		}
		using HttpClientHandler handler = new HttpClientHandler
		{
			AllowAutoRedirect = true,
			MaxAutomaticRedirections = 10
		};
		using HttpClient cli = new HttpClient(handler)
		{
			Timeout = TimeSpan.FromMinutes(10.0)
		};
		cli.DefaultRequestHeaders.UserAgent.ParseAdd($"R-check/{AppVersion}");
		using (HttpResponseMessage resp = await cli.GetAsync(url, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(continueOnCapturedContext: false))
		{
			resp.EnsureSuccessStatusCode();
			long total = resp.Content.Headers.ContentLength.GetValueOrDefault();
			using Stream src = await resp.Content.ReadAsStreamAsync().ConfigureAwait(continueOnCapturedContext: false);
			using FileStream dst = File.Create(dest);
			byte[] buf = new byte[81920];
			long got = 0L;
			int lastPct = -1;
			while (true)
			{
				int num;
				int read = (num = await src.ReadAsync(buf).ConfigureAwait(continueOnCapturedContext: false));
				if (num <= 0)
				{
					break;
				}
				await dst.WriteAsync(buf.AsMemory(0, read)).ConfigureAwait(continueOnCapturedContext: false);
				got += read;
				int num2 = (int)((total > 0) ? (got * 100 / total) : 0);
				if (num2 != lastPct)
				{
					lastPct = num2;
					status($"Качаю эталон {fileName}... {num2}%");
				}
			}
		}
		if (sha1.Length > 0 && !Sha1(dest).Equals(sha1, StringComparison.OrdinalIgnoreCase))
		{
			throw new InvalidDataException("хеш скачанного эталона не совпал с заявленным Modrinth");
		}
		return dest;
	}

	private static Dictionary<string, JarEntry> ReadJarIndex(string jarPath)
	{
		Dictionary<string, JarEntry> dictionary = new Dictionary<string, JarEntry>(StringComparer.Ordinal);
		using ZipArchive zipArchive = ZipFile.OpenRead(jarPath);
		using SHA1 sHA = SHA1.Create();
		foreach (ZipArchiveEntry entry in zipArchive.Entries)
		{
			if (entry.FullName.EndsWith("/"))
			{
				continue;
			}
			try
			{
				using Stream stream = entry.Open();
				using MemoryStream memoryStream = new MemoryStream();
				stream.CopyTo(memoryStream);
				byte[] array = memoryStream.ToArray();
				dictionary[entry.FullName] = new JarEntry
				{
					Size = array.LongLength,
					Sha1 = Convert.ToHexString(sHA.ComputeHash(array)).ToLowerInvariant()
				};
			}
			catch
			{
			}
		}
		return dictionary;
	}

	private static long FirstDiffOffset(string jarA, string jarB, string entry)
	{
		try
		{
			using ZipArchive zipArchive = ZipFile.OpenRead(jarA);
			using ZipArchive zipArchive2 = ZipFile.OpenRead(jarB);
			ZipArchiveEntry entry2 = zipArchive.GetEntry(entry);
			ZipArchiveEntry entry3 = zipArchive2.GetEntry(entry);
			if (entry2 == null || entry3 == null)
			{
				return -1L;
			}
			using Stream stream = entry2.Open();
			using Stream stream2 = entry3.Open();
			byte[] array = new byte[8192];
			byte[] array2 = new byte[8192];
			long num = 0L;
			while (true)
			{
				int num2 = stream.Read(array, 0, array.Length);
				int num3 = stream2.Read(array2, 0, array2.Length);
				int num4 = Math.Min(num2, num3);
				for (int i = 0; i < num4; i++)
				{
					if (array[i] != array2[i])
					{
						return num + i;
					}
				}
				if (num2 != num3)
				{
					return num + num4;
				}
				if (num2 == 0)
				{
					break;
				}
				num += num2;
			}
			return -1L;
		}
		catch
		{
			return -1L;
		}
	}
}
