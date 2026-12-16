using System;
using System.Collections.Generic;
using System.Text;

namespace YiupiModchecker;

internal class ClassFile
{
	public int Minor;

	public int Major;

	public CpEntry?[] CP = Array.Empty<CpEntry>();

	public int AccessFlags;

	public string ThisName = "";

	public string SuperName = "";

	public List<MemberInfo> Methods = new List<MemberInfo>();

	public List<MemberInfo> Fields = new List<MemberInfo>();

	public List<BootstrapMethod> BootstrapMethods = new List<BootstrapMethod>();

	public string Utf8(int idx)
	{
		if (idx <= 0 || idx >= CP.Length || !(CP[idx] is CpUtf8 cpUtf))
		{
			return $"#{idx}";
		}
		return cpUtf.Value;
	}

	public string ClassName(int idx)
	{
		if (idx <= 0 || idx >= CP.Length || !(CP[idx] is CpClass cpClass))
		{
			return $"#{idx}";
		}
		return Utf8(cpClass.NameIdx);
	}

	public static string ShortClass(string internalName)
	{
		string text = internalName.Replace('/', '.');
		int num = text.LastIndexOf('.');
		if (num < 0)
		{
			return text;
		}
		string text2 = text;
		int num2 = num + 1;
		return text2.Substring(num2, text2.Length - num2);
	}

	public string RefStr(int idx)
	{
		if (idx <= 0 || idx >= CP.Length || !(CP[idx] is CpRef cpRef))
		{
			return $"#{idx}";
		}
		CpNameAndType cpNameAndType = ((cpRef.NatIdx > 0 && cpRef.NatIdx < CP.Length && CP[cpRef.NatIdx] is CpNameAndType cpNameAndType2) ? cpNameAndType2 : null);
		string text = ShortClass(ClassName(cpRef.ClassIdx));
		string text2 = ((cpNameAndType != null) ? Utf8(cpNameAndType.NameIdx) : "?");
		string text3 = ((cpNameAndType != null) ? Utf8(cpNameAndType.DescIdx) : "?");
		if (text3.StartsWith('('))
		{
			return $"{text}.{text2}({ParseParams(text3.Substring(1, text3.IndexOf(')') - 1))})";
		}
		return text + "." + text2;
	}

	public string RefStrTyped(int idx)
	{
		if (idx <= 0 || idx >= CP.Length || !(CP[idx] is CpRef cpRef))
		{
			return $"#{idx}";
		}
		CpNameAndType cpNameAndType = ((cpRef.NatIdx > 0 && cpRef.NatIdx < CP.Length && CP[cpRef.NatIdx] is CpNameAndType cpNameAndType2) ? cpNameAndType2 : null);
		string text = RefStr(idx);
		if (cpNameAndType == null)
		{
			return text;
		}
		string text2 = Utf8(cpNameAndType.DescIdx);
		if (text2.StartsWith('('))
		{
			return text;
		}
		return text + " (" + ParseType(text2) + ")";
	}

	public string CpStr(int idx)
	{
		if (idx <= 0 || idx >= CP.Length)
		{
			return $"#{idx}";
		}
		CpEntry cpEntry = CP[idx];
		if (!(cpEntry is CpUtf8 cpUtf))
		{
			if (!(cpEntry is CpString cpString))
			{
				if (!(cpEntry is CpInteger cpInteger))
				{
					if (!(cpEntry is CpFloat cpFloat))
					{
						if (!(cpEntry is CpLong cpLong))
						{
							if (!(cpEntry is CpDouble cpDouble))
							{
								if (!(cpEntry is CpClass))
								{
									if (!(cpEntry is CpRef))
									{
										return $"#{idx}";
									}
									return RefStr(idx);
								}
								return ClassName(idx);
							}
							return cpDouble.Value + "d";
						}
						return cpLong.Value + "L";
					}
					return cpFloat.Value + "f";
				}
				return cpInteger.Value.ToString();
			}
			return "\"" + EscapeStr(Utf8(cpString.StrIdx)) + "\"";
		}
		return "\"" + EscapeStr(cpUtf.Value) + "\"";
	}

	private static string EscapeStr(string s)
	{
		return s.Replace("\r", "\\r").Replace("\n", "\\n").Replace("\t", "\\t");
	}

	public string FormatInvokeDynamic(int cpIdx)
	{
		if (cpIdx <= 0 || cpIdx >= CP.Length || !(CP[cpIdx] is CpInvokeDynamic cpInvokeDynamic))
		{
			return $"invokedynamic #{cpIdx}";
		}
		CpNameAndType cpNameAndType = ((cpInvokeDynamic.NatIdx > 0 && cpInvokeDynamic.NatIdx < CP.Length && CP[cpInvokeDynamic.NatIdx] is CpNameAndType cpNameAndType2) ? cpNameAndType2 : null);
		string text = ((cpNameAndType != null) ? Utf8(cpNameAndType.NameIdx) : "?");
		string text2 = ((cpNameAndType != null) ? Utf8(cpNameAndType.DescIdx) : "?");
		string bootstrapRecipe = GetBootstrapRecipe(cpInvokeDynamic.BootstrapIdx);
		if (bootstrapRecipe != null)
		{
			string text3 = FormatConcatRecipe(bootstrapRecipe);
			return "invokedynamic concat → \"" + text3 + "\" " + text2;
		}
		return "invokedynamic " + text + " " + text2;
	}

	private string? GetBootstrapRecipe(int bootstrapIdx)
	{
		if (bootstrapIdx < 0 || bootstrapIdx >= BootstrapMethods.Count)
		{
			return null;
		}
		string text = null;
		int[] arguments = BootstrapMethods[bootstrapIdx].Arguments;
		foreach (int num in arguments)
		{
			if (num <= 0 || num >= CP.Length)
			{
				continue;
			}
			CpEntry cpEntry = CP[num];
			string text2 = ((cpEntry is CpString cpString) ? Utf8(cpString.StrIdx) : ((!(cpEntry is CpUtf8 cpUtf)) ? "" : cpUtf.Value));
			string text3 = text2;
			if (!string.IsNullOrEmpty(text3))
			{
				if (text3.Contains('\u0001') || text3.Contains('\u0002'))
				{
					return text3;
				}
				if (text == null && text3.Length >= 2 && !text3.StartsWith("Ljava/", StringComparison.Ordinal))
				{
					text = text3;
				}
			}
		}
		return text;
	}

	private static string FormatConcatRecipe(string recipe)
	{
		StringBuilder stringBuilder = new StringBuilder();
		int num = 1;
		foreach (char c in recipe)
		{
			switch (c)
			{
			case '\u0001':
			case '\u0002':
			case '\u0003':
				stringBuilder.Append('{').Append(num++).Append('}');
				break;
			case '\0':
				stringBuilder.Append("\\0");
				break;
			default:
				stringBuilder.Append(c);
				break;
			}
		}
		return stringBuilder.ToString();
	}

	public static string ParseParams(string desc)
	{
		List<string> list = new List<string>();
		int i = 0;
		while (i < desc.Length)
		{
			list.Add(ParseTypeAt(desc, ref i));
		}
		return string.Join(", ", list);
	}

	public static string ParseType(string desc)
	{
		int i = 0;
		return ParseTypeAt(desc, ref i);
	}

	private static string ParseTypeAt(string desc, ref int i)
	{
		int start = i;
		while (i < desc.Length && desc[i] == '[') i++;
		int dimensions = i - start;
		if (dimensions > 255) throw new FormatException("Некорректная размерность массива JVM.");
		if (dimensions > 0) return ParseTypeAt(desc, ref i) + string.Concat(System.Linq.Enumerable.Repeat("[]", dimensions));
		if (i >= desc.Length)
		{
			return "?";
		}
		char c = desc[i++];
		switch (c)
		{
		case 'V':
			return "void";
		case 'Z':
			return "boolean";
		case 'B':
			return "byte";
		case 'C':
			return "char";
		case 'S':
			return "short";
		case 'I':
			return "int";
		case 'J':
			return "long";
		case 'F':
			return "float";
		case 'D':
			return "double";
		case 'L':
		{
			int num = desc.IndexOf(';', i);
			string internalName;
			if (num < 0)
			{
				int num2 = i;
				internalName = desc.Substring(num2, desc.Length - num2);
			}
			else
			{
				int num2 = i;
				internalName = desc.Substring(num2, num - num2).Replace('/', '.');
			}
			i = ((num >= 0) ? (num + 1) : desc.Length);
			return ShortClass(internalName);
		}
		default:
			return c.ToString();
		}
	}
}
