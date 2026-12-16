using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace YiupiModchecker;

internal static class RuntimeScan
{
	private struct IO_STATUS_BLOCK
	{
		public nint Status;

		public nint Information;
	}

	private struct PROCESS_BASIC_INFORMATION
	{
		public nint Reserved1;

		public nint PebBaseAddress;

		public nint Reserved2_0;

		public nint Reserved2_1;

		public nint UniqueProcessId;

		public nint Reserved3;
	}

	private struct MEMORY_BASIC_INFORMATION
	{
		public nint BaseAddress;

		public nint AllocationBase;

		public uint AllocationProtect;

		public nint RegionSize;

		public uint State;

		public uint Protect;

		public uint Type;
	}

	#pragma warning disable CS0649 // Filled by Marshal.PtrToStructure
	private struct SYSTEM_HANDLE_ENTRY
	{
		public nint Object;

		public nint UniqueProcessId;

		public nint HandleValue;

		public uint GrantedAccess;

		public ushort CreatorBackTraceIndex;

		public ushort ObjectTypeIndex;

		public uint HandleAttributes;

		public uint Reserved;
	}
	#pragma warning restore CS0649

	public sealed class OpenFile
	{
		public string Path = "";

		public bool Deleted;
	}

	public sealed class JvmInfo
	{
		public int Pid;

		public string Exe = "";

		public string CommandLine = "";

		public DateTime Started;

		public string? GameDir;

		public List<string> Flags = new List<string>();

		public List<OpenFile> OpenJars = new List<OpenFile>();

		public List<string> MemoryHits = new List<string>();

		public string? Error;

		public TimeSpan Uptime => DateTime.Now - Started;
	}

	private const int PROCESS_QUERY_LIMITED_INFORMATION = 4096;

	private const int PROCESS_VM_READ = 16;

	private const int PROCESS_DUP_HANDLE = 64;

	private const int FILE_TYPE_DISK = 1;

	private const int SystemExtendedHandleInformation = 64;

	private const int ObjectNameInformation = 1;

	private const int ObjectTypeInformation = 2;

	private const int DUPLICATE_SAME_ACCESS = 2;

	private const uint MEM_COMMIT = 4096u;

	private const uint PAGE_GUARD = 256u;

	private const uint PAGE_NOACCESS = 1u;

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern nint OpenProcess(int access, bool inherit, int pid);

	[DllImport("kernel32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static extern bool CloseHandle(nint h);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern bool ReadProcessMemory(nint h, nint addr, byte[] buf, nint size, out nint read);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern nint VirtualQueryEx(nint h, nint addr, out MEMORY_BASIC_INFORMATION mbi, nint len);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern bool DuplicateHandle(nint srcProc, nint srcHandle, nint dstProc, out nint dstHandle, int access, bool inherit, int options);

	[DllImport("kernel32.dll")]
	private static extern nint GetCurrentProcess();

	[DllImport("kernel32.dll")]
	private static extern int GetFileType(nint h);

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	private static extern int QueryDosDevice(string device, StringBuilder target, int max);

	[DllImport("ntdll.dll")]
	private static extern int NtQueryInformationProcess(nint h, int cls, ref PROCESS_BASIC_INFORMATION pbi, int len, out int ret);

	[DllImport("ntdll.dll")]
	private static extern int NtQuerySystemInformation(int cls, nint buf, int len, out int ret);

	[DllImport("ntdll.dll")]
	private static extern int NtQueryObject(nint h, int cls, nint buf, int len, out int ret);

	[DllImport("ntdll.dll")]
	private static extern int NtQueryInformationFile(nint h, ref IO_STATUS_BLOCK iosb, nint buf, int len, int cls);

	public static List<Process> FindJvms()
	{
		List<Process> list = new List<Process>();
		Process[] processes = Process.GetProcesses();
		foreach (Process process in processes)
		{
			try
			{
				bool flag;
				switch (process.ProcessName.ToLowerInvariant())
				{
				case "java":
				case "javaw":
				case "javaw.exe":
				case "java.exe":
					flag = true;
					break;
				default:
					flag = false;
					break;
				}
				bool num = flag;
				bool flag2 = false;
				if (!num)
				{
					string text = TryGetExePath(process);
					flag2 = text != null && (text.Contains("\\bin\\java", StringComparison.OrdinalIgnoreCase) || text.EndsWith("javaw.exe", StringComparison.OrdinalIgnoreCase));
				}
				if (num || flag2)
				{
					list.Add(process);
				}
				else
				{
					process.Dispose();
				}
			}
			catch
			{
				try
				{
					process.Dispose();
				}
				catch
				{
				}
			}
		}
		return list;
	}

	private static string? TryGetExePath(Process p)
	{
		try
		{
			return p.MainModule?.FileName;
		}
		catch
		{
			return null;
		}
	}

	public static HashSet<string> LoadedJarPaths()
	{
		HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (Process item in FindJvms())
		{
			nint num = OpenProcess(4176, inherit: false, item.Id);
			if (num == IntPtr.Zero)
			{
				item.Dispose();
				continue;
			}
			try
			{
				foreach (OpenFile item2 in ListOpenFiles(num, item.Id))
				{
					if (item2.Path.EndsWith(".jar", StringComparison.OrdinalIgnoreCase))
					{
						hashSet.Add(item2.Path);
					}
				}
			}
			catch
			{
			}
			finally
			{
				CloseHandle(num);
				item.Dispose();
			}
		}
		return hashSet;
	}

	public static JvmInfo Inspect(Process p, IEnumerable<string>? memorySignatures = null, bool scanMemory = false, int memoryBudgetMs = 20000)
	{
		JvmInfo jvmInfo = new JvmInfo
		{
			Pid = p.Id
		};
		try
		{
			jvmInfo.Exe = TryGetExePath(p) ?? p.ProcessName;
		}
		catch
		{
		}
		try
		{
			jvmInfo.Started = p.StartTime;
		}
		catch
		{
			jvmInfo.Started = DateTime.Now;
		}
		nint num = OpenProcess(4176, inherit: false, p.Id);
		if (num == IntPtr.Zero)
		{
			jvmInfo.Error = "нет доступа к процессу - запусти R-check от администратора";
			return jvmInfo;
		}
		try
		{
			jvmInfo.CommandLine = ReadCommandLine(num) ?? "";
			ParseCommandLine(jvmInfo);
			jvmInfo.OpenJars = ListOpenFiles(num, p.Id);
			if (scanMemory && memorySignatures != null)
			{
				jvmInfo.MemoryHits = ScanMemory(num, memorySignatures, memoryBudgetMs);
			}
		}
		catch (Exception ex)
		{
			jvmInfo.Error = ex.Message;
		}
		finally
		{
			CloseHandle(num);
		}
		return jvmInfo;
	}

	private static string? ReadCommandLine(nint h)
	{
		PROCESS_BASIC_INFORMATION pbi = default(PROCESS_BASIC_INFORMATION);
		if (NtQueryInformationProcess(h, 0, ref pbi, Marshal.SizeOf(pbi), out var _) != 0)
		{
			return null;
		}
		if (pbi.PebBaseAddress == IntPtr.Zero)
		{
			return null;
		}
		if (!ReadPtr(h, pbi.PebBaseAddress + 32, out var val))
		{
			return null;
		}
		if (val == IntPtr.Zero)
		{
			return null;
		}
		byte[] array = new byte[16];
		if (!Read(h, val + 112, array))
		{
			return null;
		}
		int num = BitConverter.ToUInt16(array, 0);
		long num2 = BitConverter.ToInt64(array, 8);
		if (num <= 0 || num > 65536 || num2 == 0L)
		{
			return null;
		}
		byte[] array2 = new byte[num];
		if (!Read(h, (nint)num2, array2))
		{
			return null;
		}
		return Encoding.Unicode.GetString(array2);
	}

	private static bool Read(nint h, nint addr, byte[] buf)
	{
		if (ReadProcessMemory(h, addr, buf, buf.Length, out var read))
		{
			return (long)read == buf.Length;
		}
		return false;
	}

	private static bool ReadPtr(nint h, nint addr, out nint val)
	{
		byte[] array = new byte[8];
		val = IntPtr.Zero;
		if (!Read(h, addr, array))
		{
			return false;
		}
		val = (nint)BitConverter.ToInt64(array, 0);
		return true;
	}

	public static void ParseCommandLine(JvmInfo info)
	{
		string commandLine = info.CommandLine;
		if (string.IsNullOrEmpty(commandLine))
		{
			return;
		}
		Match match = Regex.Match(commandLine, "--gameDir\\s+\"([^\"]+)\"");
		if (!match.Success)
		{
			match = Regex.Match(commandLine, "--gameDir\\s+(\\S+)");
		}
		if (!match.Success)
		{
			match = Regex.Match(commandLine, "-Dminecraft\\.appDir=([^\\s\"]+)");
		}
		if (match.Success)
		{
			info.GameDir = match.Groups[1].Value.Trim('"').TrimEnd('\\');
		}
		foreach (Match item in Regex.Matches(commandLine, "-javaagent:([^\\s\"]+)"))
		{
			info.Flags.Add("-javaagent: " + item.Groups[1].Value + " - агент правит байткод при старте JVM");
		}
		foreach (Match item2 in Regex.Matches(commandLine, "-Dfabric\\.addMods=([^\\s\"]+)"))
		{
			info.Flags.Add("fabric.addMods: " + item2.Groups[1].Value + " - моды грузятся мимо папки mods");
		}
		if (commandLine.Contains("-Dfabric.debug.disableClassPathIsolation", StringComparison.OrdinalIgnoreCase))
		{
			info.Flags.Add("отключена изоляция classpath у Fabric");
		}
		Match match4 = Regex.Match(commandLine, "-c[pP]\\s+\"?([^\"]+?)\"?(?=\\s+-|\\s*$)");
		if (!match4.Success || info.GameDir == null)
		{
			return;
		}
		string[] array = match4.Groups[1].Value.Split(';');
		for (int i = 0; i < array.Length; i++)
		{
			string text = array[i].Trim();
			if (text.EndsWith(".jar", StringComparison.OrdinalIgnoreCase) && !text.Contains(info.GameDir, StringComparison.OrdinalIgnoreCase) && !text.Contains("\\libraries\\", StringComparison.OrdinalIgnoreCase) && !text.Contains("\\versions\\", StringComparison.OrdinalIgnoreCase))
			{
				info.Flags.Add("classpath вне инстанса: " + text);
			}
		}
	}

	public static List<OpenFile> ListOpenFiles(nint proc, int pid)
	{
		List<OpenFile> list = new List<OpenFile>();
		HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		int num = 1048576;
		nint num2 = Marshal.AllocHGlobal(num);
		try
		{
			int num3;
			int ret;
			while ((num3 = NtQuerySystemInformation(64, num2, num, out ret)) == -1073741820)
			{
				Marshal.FreeHGlobal(num2);
				num = Math.Max(ret, num * 2);
				if (num > 268435456)
				{
					return list;
				}
				num2 = Marshal.AllocHGlobal(num);
			}
			if (num3 != 0)
			{
				return list;
			}
			long num4 = Marshal.ReadInt64(num2);
			int num5 = Marshal.SizeOf<SYSTEM_HANDLE_ENTRY>();
			nint num6 = num2 + 16;
			nint currentProcess = GetCurrentProcess();
			Dictionary<string, string> drives = DriveMap();
			long num7 = 0L;
			while (num7 < num4)
			{
				SYSTEM_HANDLE_ENTRY sYSTEM_HANDLE_ENTRY;
				try
				{
					sYSTEM_HANDLE_ENTRY = Marshal.PtrToStructure<SYSTEM_HANDLE_ENTRY>(num6);
				}
				catch
				{
					break;
				}
				if ((int)sYSTEM_HANDLE_ENTRY.UniqueProcessId == pid && DuplicateHandle(proc, sYSTEM_HANDLE_ENTRY.HandleValue, currentProcess, out var dstHandle, 0, inherit: false, 2))
				{
					try
					{
						bool flag;
						string text2;
						if (GetFileType(dstHandle) == 1 && IsFileHandle(dstHandle))
						{
							flag = false;
							string text = QueryName(dstHandle);
							if (!string.IsNullOrEmpty(text))
							{
								text2 = ToDosPath(text, drives);
								goto IL_012f;
							}
							string text3 = QueryFileNameOnly(dstHandle);
							if (!string.IsNullOrEmpty(text3))
							{
								flag = true;
								text2 = GuessDrive(text3);
								goto IL_012f;
							}
						}
						goto end_IL_00d0;
						IL_012f:
						if ((text2.EndsWith(".jar", StringComparison.OrdinalIgnoreCase) || text2.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) || text2.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)) && hashSet.Add(text2))
						{
							list.Add(new OpenFile
							{
								Path = text2,
								Deleted = (flag || !File.Exists(text2))
							});
						}
						end_IL_00d0:;
					}
					finally
					{
						CloseHandle(dstHandle);
					}
				}
				num7++;
				num6 += num5;
			}
		}
		catch
		{
		}
		finally
		{
			Marshal.FreeHGlobal(num2);
		}
		return list;
	}

	private static bool IsFileHandle(nint h)
	{
		nint num = Marshal.AllocHGlobal(2048);
		try
		{
			if (NtQueryObject(h, 2, num, 2048, out var _) != 0)
			{
				return false;
			}
			int num2 = Marshal.ReadInt16(num);
			long num3 = Marshal.ReadInt64(num, 8);
			if (num2 <= 0 || num3 == 0L)
			{
				return false;
			}
			return (Marshal.PtrToStringUni((nint)num3, num2 / 2) ?? "").Equals("File", StringComparison.OrdinalIgnoreCase);
		}
		catch
		{
			return false;
		}
		finally
		{
			Marshal.FreeHGlobal(num);
		}
	}

	private static string? QueryName(nint h)
	{
		nint num = Marshal.AllocHGlobal(4096);
		try
		{
			if (NtQueryObject(h, 1, num, 4096, out var _) != 0)
			{
				return null;
			}
			int num2 = Marshal.ReadInt16(num);
			long num3 = Marshal.ReadInt64(num, 8);
			if (num2 <= 0 || num3 == 0L)
			{
				return null;
			}
			return Marshal.PtrToStringUni((nint)num3, num2 / 2);
		}
		catch
		{
			return null;
		}
		finally
		{
			Marshal.FreeHGlobal(num);
		}
	}

	private static string? QueryFileNameOnly(nint h)
	{
		nint num = Marshal.AllocHGlobal(4096);
		try
		{
			IO_STATUS_BLOCK iosb = default(IO_STATUS_BLOCK);
			if (NtQueryInformationFile(h, ref iosb, num, 4096, 9) != 0)
			{
				return null;
			}
			int num2 = Marshal.ReadInt32(num);
			if (num2 <= 0 || num2 > 4000)
			{
				return null;
			}
			return Marshal.PtrToStringUni(num + 4, num2 / 2);
		}
		catch
		{
			return null;
		}
		finally
		{
			Marshal.FreeHGlobal(num);
		}
	}

	private static string GuessDrive(string rel)
	{
		string text = Path.GetDirectoryName(rel) ?? "";
		DriveInfo[] drives = DriveInfo.GetDrives();
		foreach (DriveInfo driveInfo in drives)
		{
			if (driveInfo.DriveType != DriveType.Fixed || !driveInfo.IsReady)
			{
				continue;
			}
			string text2 = driveInfo.Name.TrimEnd('\\');
			try
			{
				if (Directory.Exists(text2 + text))
				{
					return text2 + rel;
				}
			}
			catch
			{
			}
		}
		return "?:" + rel;
	}

	private static Dictionary<string, string> DriveMap()
	{
		Dictionary<string, string> dictionary = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		StringBuilder stringBuilder = new StringBuilder(512);
		DriveInfo[] drives = DriveInfo.GetDrives();
		for (int i = 0; i < drives.Length; i++)
		{
			string text = drives[i].Name.TrimEnd('\\');
			if (QueryDosDevice(text, stringBuilder, stringBuilder.Capacity) != 0)
			{
				dictionary[stringBuilder.ToString()] = text;
			}
		}
		return dictionary;
	}

	private static string ToDosPath(string ntPath, Dictionary<string, string> drives)
	{
		foreach (KeyValuePair<string, string> drife in drives)
		{
			if (ntPath.StartsWith(drife.Key, StringComparison.OrdinalIgnoreCase))
			{
				string value = drife.Value;
				int length = drife.Key.Length;
				return value + ntPath.Substring(length, ntPath.Length - length);
			}
		}
		return ntPath;
	}

	public static List<string> ScanMemory(nint proc, IEnumerable<string> signatures, int budgetMs = 20000, long maxBytes = 4294967296L)
	{
		List<string> list = new List<string>();
		List<byte[]> list2 = new List<byte[]>();
		List<string> list3 = new List<string>();
		foreach (string signature in signatures)
		{
			if (!string.IsNullOrEmpty(signature) && signature.Length >= 5)
			{
				list2.Add(Encoding.ASCII.GetBytes(signature.ToLowerInvariant()));
				list3.Add(signature);
			}
		}
		if (list2.Count == 0)
		{
			return list;
		}
		bool[] array = new bool[256];
		foreach (byte[] item in list2)
		{
			array[item[0]] = true;
			array[(uint)char.ToUpperInvariant((char)item[0])] = true;
		}
		HashSet<int> found = new HashSet<int>();
		Stopwatch stopwatch = Stopwatch.StartNew();
		long num = 0L;
		nint num2 = IntPtr.Zero;
		byte[] array2 = new byte[4194304];
		MEMORY_BASIC_INFORMATION mbi;
		while (stopwatch.ElapsedMilliseconds < budgetMs && num < maxBytes && VirtualQueryEx(proc, num2, out mbi, Marshal.SizeOf<MEMORY_BASIC_INFORMATION>()) != IntPtr.Zero)
		{
			long num3 = mbi.RegionSize;
			if (num3 <= 0)
			{
				break;
			}
			if (mbi.State == 4096 && (mbi.Protect & 0x100) == 0 && (mbi.Protect & 1) == 0)
			{
				int num5;
				for (long num4 = 0L; num4 < num3; num4 += num5)
				{
					if (stopwatch.ElapsedMilliseconds >= budgetMs)
					{
						break;
					}
					if (num >= maxBytes)
					{
						break;
					}
					num5 = (int)Math.Min(array2.Length, num3 - num4);
					if (ReadProcessMemory(proc, (nint)(mbi.BaseAddress + num4), array2, num5, out var read) && (long)read > 0L)
					{
						Search(array2, (int)read, list2, list3, array, found, list);
						num += read;
					}
				}
			}
			long num6 = mbi.BaseAddress + num3;
			if (num6 <= num2)
			{
				break;
			}
			num2 = (nint)num6;
		}
		return list;
	}

	private static void Search(byte[] buf, int len, List<byte[]> pats, List<string> names, bool[] firstByte, HashSet<int> found, List<string> hits)
	{
		for (int i = 0; i < len; i++)
		{
			if (!firstByte[buf[i]])
			{
				continue;
			}
			for (int j = 0; j < pats.Count; j++)
			{
				if (!found.Contains(j))
				{
					byte[] array = pats[j];
					if (i + array.Length <= len && MatchAscii(buf, i, array))
					{
						found.Add(j);
						hits.Add(names[j]);
					}
					else if (i + array.Length * 2 <= len && MatchWide(buf, i, array))
					{
						found.Add(j);
						hits.Add(names[j] + " (utf-16)");
					}
				}
			}
		}
	}

	private static bool MatchAscii(byte[] b, int at, byte[] pat)
	{
		for (int i = 0; i < pat.Length; i++)
		{
			if (Lower(b[at + i]) != pat[i])
			{
				return false;
			}
		}
		return true;
	}

	private static bool MatchWide(byte[] b, int at, byte[] pat)
	{
		for (int i = 0; i < pat.Length; i++)
		{
			if (b[at + i * 2 + 1] != 0)
			{
				return false;
			}
			if (Lower(b[at + i * 2]) != pat[i])
			{
				return false;
			}
		}
		return true;
	}

	private static byte Lower(byte b)
	{
		return (byte)((b >= 65 && b <= 90) ? (b + 32) : b);
	}
}
