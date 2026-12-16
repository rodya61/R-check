using System;
using System.Collections.Generic;
using System.Text;

namespace YiupiModchecker;

internal static class ClassFileParser
{
	public static ClassFile? Parse(byte[] data)
	{
		try
		{
			BigEndianReader bigEndianReader = new BigEndianReader(data);
			if (bigEndianReader.ReadU4() != 3405691582u)
			{
				return null;
			}
			ClassFile classFile = new ClassFile
			{
				Minor = bigEndianReader.ReadU2(),
				Major = bigEndianReader.ReadU2()
			};
			int num = bigEndianReader.ReadU2();
			classFile.CP = new CpEntry[num];
			for (int i = 1; i < num; i++)
			{
				byte b = bigEndianReader.ReadU1();
				CpEntry[] cP = classFile.CP;
				int num2 = i;
				cP[num2] = b switch
				{
					1 => new CpUtf8(bigEndianReader.ReadUtf8()), 
					3 => new CpInteger(bigEndianReader.ReadI4()), 
					4 => new CpFloat(bigEndianReader.ReadF4()), 
					5 => new CpLong(bigEndianReader.ReadI8()), 
					6 => new CpDouble(bigEndianReader.ReadF8()), 
					7 => new CpClass(bigEndianReader.ReadU2()), 
					8 => new CpString(bigEndianReader.ReadU2()), 
					9 => new CpRef(bigEndianReader.ReadU2(), bigEndianReader.ReadU2()), 
					10 => new CpRef(bigEndianReader.ReadU2(), bigEndianReader.ReadU2()), 
					11 => new CpRef(bigEndianReader.ReadU2(), bigEndianReader.ReadU2()), 
					12 => new CpNameAndType(bigEndianReader.ReadU2(), bigEndianReader.ReadU2()), 
					15 => new CpMethodHandle(bigEndianReader.ReadU1(), bigEndianReader.ReadU2()), 
					16 => new CpClass(bigEndianReader.ReadU2()), 
					17 => new CpDynamic(bigEndianReader.ReadU2(), bigEndianReader.ReadU2()), 
					18 => new CpInvokeDynamic(bigEndianReader.ReadU2(), bigEndianReader.ReadU2()), 
					19 => new CpClass(bigEndianReader.ReadU2()), 
					20 => new CpClass(bigEndianReader.ReadU2()), 
					_ => throw new Exception($"Unknown CP tag {b} at index {i}"), 
				};
				if (b == 5 || b == 6)
				{
					i++;
				}
			}
			classFile.AccessFlags = bigEndianReader.ReadU2();
			classFile.ThisName = classFile.ClassName(bigEndianReader.ReadU2()).Replace('/', '.');
			classFile.SuperName = classFile.ClassName(bigEndianReader.ReadU2()).Replace('/', '.');
			int num3 = bigEndianReader.ReadU2();
			for (int j = 0; j < num3; j++)
			{
				bigEndianReader.ReadU2();
			}
			classFile.Fields = ReadMembers(bigEndianReader, classFile);
			classFile.Methods = ReadMembers(bigEndianReader, classFile);
			foreach (AttrInfo item in ReadAttrs(bigEndianReader, classFile))
			{
				if (item.Name == "BootstrapMethods")
				{
					classFile.BootstrapMethods = ParseBootstrapMethods(item.Data);
				}
			}
			return classFile;
		}
		catch
		{
			return null;
		}
	}

	private static List<BootstrapMethod> ParseBootstrapMethods(byte[] data)
	{
		List<BootstrapMethod> list = new List<BootstrapMethod>();
		BigEndianReader bigEndianReader = new BigEndianReader(data);
		int num = bigEndianReader.ReadU2();
		for (int i = 0; i < num; i++)
		{
			int methodHandleIdx = bigEndianReader.ReadU2();
			int num2 = bigEndianReader.ReadU2();
			int[] array = new int[num2];
			for (int j = 0; j < num2; j++)
			{
				array[j] = bigEndianReader.ReadU2();
			}
			list.Add(new BootstrapMethod
			{
				MethodHandleIdx = methodHandleIdx,
				Arguments = array
			});
		}
		return list;
	}

	private static List<MemberInfo> ReadMembers(BigEndianReader r, ClassFile cf)
	{
		int num = r.ReadU2();
		List<MemberInfo> list = new List<MemberInfo>(num);
		for (int i = 0; i < num; i++)
		{
			MemberInfo memberInfo = new MemberInfo
			{
				Flags = r.ReadU2(),
				Name = cf.Utf8(r.ReadU2()),
				Desc = cf.Utf8(r.ReadU2())
			};
			memberInfo.Attrs = ReadAttrs(r, cf);
			foreach (AttrInfo attr in memberInfo.Attrs)
			{
				if (attr.Name == "Code")
				{
					memberInfo.Code = ParseCode(attr.Data, cf);
				}
			}
			list.Add(memberInfo);
		}
		return list;
	}

	private static List<AttrInfo> ReadAttrs(BigEndianReader r, ClassFile cf)
	{
		int num = r.ReadU2();
		List<AttrInfo> list = new List<AttrInfo>(num);
		for (int i = 0; i < num; i++)
		{
			string name = cf.Utf8(r.ReadU2());
			int n = r.ReadI4();
			byte[] data = r.ReadBytes(n);
			list.Add(new AttrInfo
			{
				Name = name,
				Data = data
			});
		}
		return list;
	}

	private static CodeAttr ParseCode(byte[] data, ClassFile cf)
	{
		BigEndianReader bigEndianReader = new BigEndianReader(data);
		CodeAttr codeAttr = new CodeAttr
		{
			MaxStack = bigEndianReader.ReadU2(),
			MaxLocals = bigEndianReader.ReadU2()
		};
		int n = bigEndianReader.ReadI4();
		codeAttr.Code = bigEndianReader.ReadBytes(n);
		int num = bigEndianReader.ReadU2();
		for (int i = 0; i < num; i++)
		{
			codeAttr.Exceptions.Add(new ExceptionEntry
			{
				Start = bigEndianReader.ReadU2(),
				End = bigEndianReader.ReadU2(),
				Handler = bigEndianReader.ReadU2(),
				CatchType = bigEndianReader.ReadU2()
			});
		}
		return codeAttr;
	}

	public static string Disassemble(ClassFile cf)
	{
		StringBuilder stringBuilder = new StringBuilder(4096, 8_000_000);
		string value = AccessStr(cf.AccessFlags, isClass: true);
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder3 = stringBuilder2;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(8, 2, stringBuilder2);
		handler.AppendFormatted(value);
		handler.AppendLiteral("class ");
		handler.AppendFormatted(ClassFile.ShortClass(cf.ThisName));
		handler.AppendLiteral(" {");
		stringBuilder3.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder4 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(7, 1, stringBuilder2);
		handler.AppendLiteral("    // ");
		handler.AppendFormatted(cf.ThisName);
		stringBuilder4.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder5 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(30, 3, stringBuilder2);
		handler.AppendLiteral("    // ClassVersion: ");
		handler.AppendFormatted(cf.Major);
		handler.AppendLiteral(".");
		handler.AppendFormatted(cf.Minor);
		handler.AppendLiteral(" (Java ");
		handler.AppendFormatted(JavaVersion(cf.Major));
		handler.AppendLiteral(")");
		stringBuilder5.AppendLine(ref handler);
		if (!string.IsNullOrEmpty(cf.SuperName) && cf.SuperName != "java.lang.Object")
		{
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder6 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(15, 1, stringBuilder2);
			handler.AppendLiteral("    // extends ");
			handler.AppendFormatted(cf.SuperName);
			stringBuilder6.AppendLine(ref handler);
		}
		stringBuilder.AppendLine();
		foreach (MemberInfo field in cf.Fields)
		{
			string value2 = AccessStr(field.Flags, isClass: false);
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder7 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(6, 3, stringBuilder2);
			handler.AppendLiteral("    ");
			handler.AppendFormatted(value2);
			handler.AppendFormatted(ClassFile.ParseType(field.Desc));
			handler.AppendLiteral(" ");
			handler.AppendFormatted(field.Name);
			handler.AppendLiteral(";");
			stringBuilder7.AppendLine(ref handler);
		}
		if (cf.Fields.Count > 0)
		{
			stringBuilder.AppendLine();
		}
		foreach (MemberInfo method in cf.Methods)
		{
			string value3 = AccessStr(method.Flags, isClass: false);
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder8 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(6, 2, stringBuilder2);
			handler.AppendLiteral("    ");
			handler.AppendFormatted(value3);
			handler.AppendFormatted(FormatMethod(method.Name, method.Desc));
			handler.AppendLiteral(" {");
			stringBuilder8.AppendLine(ref handler);
			if (method.Code != null)
			{
				DisassembleCode(method.Code, cf, stringBuilder);
			}
			stringBuilder.AppendLine("    }");
			stringBuilder.AppendLine();
		}
		stringBuilder.AppendLine("}");
		return stringBuilder.ToString();
	}

	private static string JavaVersion(int major)
	{
		return major switch
		{
			52 => "8", 
			53 => "9", 
			54 => "10", 
			55 => "11", 
			56 => "12", 
			57 => "13", 
			58 => "14", 
			59 => "15", 
			60 => "16", 
			61 => "17", 
			62 => "18", 
			63 => "19", 
			64 => "20", 
			65 => "21", 
			66 => "22", 
			_ => major.ToString(), 
		};
	}

	private static void DisassembleCode(CodeAttr code, ClassFile cf, StringBuilder sb)
	{
		StringBuilder stringBuilder = sb;
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(31, 2, stringBuilder);
		handler.AppendLiteral("        // MaxStack=");
		handler.AppendFormatted(code.MaxStack);
		handler.AppendLiteral(" MaxLocals=");
		handler.AppendFormatted(code.MaxLocals);
		stringBuilder2.AppendLine(ref handler);
		HashSet<int> hashSet = new HashSet<int>();
		foreach (ExceptionEntry exception in code.Exceptions)
		{
			hashSet.Add(exception.Start);
			hashSet.Add(exception.End);
			hashSet.Add(exception.Handler);
		}
		byte[] code2 = code.Code;
		int num = 0;
		while (num < code2.Length)
		{
			int num2 = code2[num] & 0xFF;
			int num3 = num + OpSize(code2, num);
			if (num3 <= num || num3 > code2.Length) throw new FormatException("Некорректная инструкция JVM.");
			switch (num2)
			{
			case 153:
			case 154:
			case 155:
			case 156:
			case 157:
			case 158:
			case 159:
			case 160:
			case 161:
			case 162:
			case 163:
			case 164:
			case 165:
			case 166:
			case 167:
			case 168:
				hashSet.Add(num + (short)((code2[num + 1] << 8) | code2[num + 2]));
				break;
			case 200:
				hashSet.Add(num + ((code2[num + 1] << 24) | (code2[num + 2] << 16) | (code2[num + 3] << 8) | code2[num + 4]));
				break;
			}
			num = num3;
		}
		foreach (ExceptionEntry exception2 in code.Exceptions)
		{
			string value = ((exception2.CatchType == 0) ? "any" : ClassFile.ShortClass(cf.ClassName(exception2.CatchType)));
			stringBuilder = sb;
			StringBuilder stringBuilder3 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(42, 4, stringBuilder);
			handler.AppendLiteral("        // TryCatch: L");
			handler.AppendFormatted(exception2.Start);
			handler.AppendLiteral(" to L");
			handler.AppendFormatted(exception2.End);
			handler.AppendLiteral(" handled by L");
			handler.AppendFormatted(exception2.Handler);
			handler.AppendLiteral(": ");
			handler.AppendFormatted(value);
			stringBuilder3.AppendLine(ref handler);
		}
		int size;
		for (int i = 0; i < code2.Length; i += size)
		{
			if (hashSet.Contains(i))
			{
				stringBuilder = sb;
				StringBuilder stringBuilder4 = stringBuilder;
				handler = new StringBuilder.AppendInterpolatedStringHandler(10, 1, stringBuilder);
				handler.AppendLiteral("        L");
				handler.AppendFormatted(i);
				handler.AppendLiteral(":");
				stringBuilder4.AppendLine(ref handler);
			}
			string value2 = FormatInstr(code2, i, cf, out size);
			stringBuilder = sb;
			StringBuilder stringBuilder5 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(10, 2, stringBuilder);
			handler.AppendLiteral("        ");
			handler.AppendFormatted(i, 5);
			handler.AppendLiteral(": ");
			handler.AppendFormatted(value2);
			stringBuilder5.AppendLine(ref handler);
		}
	}

	private static string FormatInstr(byte[] ops, int pc, ClassFile cf, out int size)
	{
		int num = ops[pc] & 0xFF;
		size = OpSize(ops, pc);
		return num switch
		{
			0 => "nop", 
			1 => "aconst_null", 
			2 => "iconst_m1", 
			3 => "iconst_0", 
			4 => "iconst_1", 
			5 => "iconst_2", 
			6 => "iconst_3", 
			7 => "iconst_4", 
			8 => "iconst_5", 
			9 => "lconst_0", 
			10 => "lconst_1", 
			11 => "fconst_0", 
			12 => "fconst_1", 
			13 => "fconst_2", 
			14 => "dconst_0", 
			15 => "dconst_1", 
			16 => $"bipush {(sbyte)ops[pc + 1]}", 
			17 => $"sipush {i(1)}", 
			18 => "ldc " + cf.CpStr(u2(1)), 
			19 => "ldc_w " + cf.CpStr(u(1)), 
			20 => "ldc2_w " + cf.CpStr(u(1)), 
			21 => $"iload {u2(1)}", 
			22 => $"lload {u2(1)}", 
			23 => $"fload {u2(1)}", 
			24 => $"dload {u2(1)}", 
			25 => $"aload {u2(1)}", 
			26 => "iload_0", 
			27 => "iload_1", 
			28 => "iload_2", 
			29 => "iload_3", 
			30 => "lload_0", 
			31 => "lload_1", 
			32 => "lload_2", 
			33 => "lload_3", 
			34 => "fload_0", 
			35 => "fload_1", 
			36 => "fload_2", 
			37 => "fload_3", 
			38 => "dload_0", 
			39 => "dload_1", 
			40 => "dload_2", 
			41 => "dload_3", 
			42 => "aload_0", 
			43 => "aload_1", 
			44 => "aload_2", 
			45 => "aload_3", 
			46 => "iaload", 
			47 => "laload", 
			48 => "faload", 
			49 => "daload", 
			50 => "aaload", 
			51 => "baload", 
			52 => "caload", 
			53 => "saload", 
			54 => $"istore {u2(1)}", 
			55 => $"lstore {u2(1)}", 
			56 => $"fstore {u2(1)}", 
			57 => $"dstore {u2(1)}", 
			58 => $"astore {u2(1)}", 
			59 => "istore_0", 
			60 => "istore_1", 
			61 => "istore_2", 
			62 => "istore_3", 
			63 => "lstore_0", 
			64 => "lstore_1", 
			65 => "lstore_2", 
			66 => "lstore_3", 
			67 => "fstore_0", 
			68 => "fstore_1", 
			69 => "fstore_2", 
			70 => "fstore_3", 
			71 => "dstore_0", 
			72 => "dstore_1", 
			73 => "dstore_2", 
			74 => "dstore_3", 
			75 => "astore_0", 
			76 => "astore_1", 
			77 => "astore_2", 
			78 => "astore_3", 
			79 => "iastore", 
			80 => "lastore", 
			81 => "fastore", 
			82 => "dastore", 
			83 => "aastore", 
			84 => "bastore", 
			85 => "castore", 
			86 => "sastore", 
			87 => "pop", 
			88 => "pop2", 
			89 => "dup", 
			90 => "dup_x1", 
			91 => "dup_x2", 
			92 => "dup2", 
			93 => "dup2_x1", 
			94 => "dup2_x2", 
			95 => "swap", 
			96 => "iadd", 
			97 => "ladd", 
			98 => "fadd", 
			99 => "dadd", 
			100 => "isub", 
			101 => "lsub", 
			102 => "fsub", 
			103 => "dsub", 
			104 => "imul", 
			105 => "lmul", 
			106 => "fmul", 
			107 => "dmul", 
			108 => "idiv", 
			109 => "ldiv", 
			110 => "fdiv", 
			111 => "ddiv", 
			112 => "irem", 
			113 => "lrem", 
			114 => "frem", 
			115 => "drem", 
			116 => "ineg", 
			117 => "lneg", 
			118 => "fneg", 
			119 => "dneg", 
			120 => "ishl", 
			121 => "lshl", 
			122 => "ishr", 
			123 => "lshr", 
			124 => "iushr", 
			125 => "lushr", 
			126 => "iand", 
			127 => "land", 
			128 => "ior", 
			129 => "lor", 
			130 => "ixor", 
			131 => "lxor", 
			132 => $"iinc {u2(1)} {(sbyte)ops[pc + 2]}", 
			133 => "i2l", 
			134 => "i2f", 
			135 => "i2d", 
			136 => "l2i", 
			137 => "l2f", 
			138 => "l2d", 
			139 => "f2i", 
			140 => "f2l", 
			141 => "f2d", 
			142 => "d2i", 
			143 => "d2l", 
			144 => "d2f", 
			145 => "i2b", 
			146 => "i2c", 
			147 => "i2s", 
			148 => "lcmp", 
			149 => "fcmpl", 
			150 => "fcmpg", 
			151 => "dcmpl", 
			152 => "dcmpg", 
			153 => $"ifeq L{pc + i(1)}", 
			154 => $"ifne L{pc + i(1)}", 
			155 => $"iflt L{pc + i(1)}", 
			156 => $"ifge L{pc + i(1)}", 
			157 => $"ifgt L{pc + i(1)}", 
			158 => $"ifle L{pc + i(1)}", 
			159 => $"if_icmpeq L{pc + i(1)}", 
			160 => $"if_icmpne L{pc + i(1)}", 
			161 => $"if_icmplt L{pc + i(1)}", 
			162 => $"if_icmpge L{pc + i(1)}", 
			163 => $"if_icmpgt L{pc + i(1)}", 
			164 => $"if_icmple L{pc + i(1)}", 
			165 => $"if_acmpeq L{pc + i(1)}", 
			166 => $"if_acmpne L{pc + i(1)}", 
			167 => $"goto L{pc + i(1)}", 
			168 => $"jsr L{pc + i(1)}", 
			169 => $"ret {u2(1)}", 
			170 => FormatTableSwitch(ops, pc), 
			171 => FormatLookupSwitch(ops, pc), 
			172 => "ireturn", 
			173 => "lreturn", 
			174 => "freturn", 
			175 => "dreturn", 
			176 => "areturn", 
			177 => "return", 
			178 => "getstatic " + cf.RefStrTyped(u(1)), 
			179 => "putstatic " + cf.RefStrTyped(u(1)), 
			180 => "getfield " + cf.RefStrTyped(u(1)), 
			181 => "putfield " + cf.RefStrTyped(u(1)), 
			182 => "invokevirtual " + cf.RefStr(u(1)), 
			183 => "invokespecial " + cf.RefStr(u(1)), 
			184 => "invokestatic " + cf.RefStr(u(1)), 
			185 => $"invokeinterface {cf.RefStr(u(1))} {u2(3)}", 
			186 => cf.FormatInvokeDynamic(u(1)), 
			187 => "new " + ClassFile.ShortClass(cf.ClassName(u(1))), 
			188 => $"newarray {u2(1)}", 
			189 => "anewarray " + ClassFile.ShortClass(cf.ClassName(u(1))), 
			190 => "arraylength", 
			191 => "athrow", 
			192 => "checkcast " + ClassFile.ShortClass(cf.ClassName(u(1))), 
			193 => "instanceof " + ClassFile.ShortClass(cf.ClassName(u(1))), 
			194 => "monitorenter", 
			195 => "monitorexit", 
			196 => FormatWide(ops, pc, cf), 
			197 => $"multianewarray {ClassFile.ShortClass(cf.ClassName(u(1)))} {u2(3)}", 
			198 => $"ifnull L{pc + i(1)}", 
			199 => $"ifnonnull L{pc + i(1)}", 
			200 => $"goto_w L{pc + ((ops[pc + 1] << 24) | (ops[pc + 2] << 16) | (ops[pc + 3] << 8) | ops[pc + 4])}", 
			201 => $"jsr_w L{pc + ((ops[pc + 1] << 24) | (ops[pc + 2] << 16) | (ops[pc + 3] << 8) | ops[pc + 4])}", 
			_ => $"unknown_0x{num:X2}", 
		};
		int i(int off)
		{
			return (short)u(off);
		}
		int u(int off)
		{
			return (ops[pc + off] << 8) | ops[pc + off + 1];
		}
		int u2(int off)
		{
			return ops[pc + off] & 0xFF;
		}
	}

	private static string FormatTableSwitch(byte[] ops, int pc)
	{
		int num = (4 - (pc + 1) % 4) % 4;
		int num2 = pc + 1 + num;
		int num3 = (ops[num2] << 24) | (ops[num2 + 1] << 16) | (ops[num2 + 2] << 8) | ops[num2 + 3];
		int value = (ops[num2 + 4] << 24) | (ops[num2 + 5] << 16) | (ops[num2 + 6] << 8) | ops[num2 + 7];
		int value2 = (ops[num2 + 8] << 24) | (ops[num2 + 9] << 16) | (ops[num2 + 10] << 8) | ops[num2 + 11];
		return $"tableswitch [{value}..{value2}] default:L{pc + num3}";
	}

	private static string FormatLookupSwitch(byte[] ops, int pc)
	{
		int num = (4 - (pc + 1) % 4) % 4;
		int num2 = pc + 1 + num;
		int num3 = (ops[num2] << 24) | (ops[num2 + 1] << 16) | (ops[num2 + 2] << 8) | ops[num2 + 3];
		int value = (ops[num2 + 4] << 24) | (ops[num2 + 5] << 16) | (ops[num2 + 6] << 8) | ops[num2 + 7];
		return $"lookupswitch npairs={value} default:L{pc + num3}";
	}

	private static string FormatWide(byte[] ops, int pc, ClassFile cf)
	{
		int num = ops[pc + 1] & 0xFF;
		int value = (ops[pc + 2] << 8) | ops[pc + 3];
		return num switch
		{
			21 => $"wide iload {value}", 
			22 => $"wide lload {value}", 
			23 => $"wide fload {value}", 
			24 => $"wide dload {value}", 
			25 => $"wide aload {value}", 
			54 => $"wide istore {value}", 
			55 => $"wide lstore {value}", 
			56 => $"wide fstore {value}", 
			57 => $"wide dstore {value}", 
			58 => $"wide astore {value}", 
			132 => $"wide iinc {value} {(short)((ops[pc + 4] << 8) | ops[pc + 5])}", 
			169 => $"wide ret {value}", 
			_ => $"wide 0x{num:X2} {value}", 
		};
	}

	private static int OpSize(byte[] ops, int pc)
	{
		switch (ops[pc] & 0xFF)
		{
		case 16:
		case 18:
		case 21:
		case 22:
		case 23:
		case 24:
		case 25:
		case 54:
		case 55:
		case 56:
		case 57:
		case 58:
		case 169:
		case 188:
			return 2;
		case 17:
		case 19:
		case 20:
		case 132:
		case 153:
		case 154:
		case 155:
		case 156:
		case 157:
		case 158:
		case 159:
		case 160:
		case 161:
		case 162:
		case 163:
		case 164:
		case 165:
		case 166:
		case 167:
		case 168:
		case 178:
		case 179:
		case 180:
		case 181:
		case 182:
		case 183:
		case 184:
		case 187:
		case 189:
		case 192:
		case 193:
		case 198:
		case 199:
			return 3;
		case 197:
			return 4;
		case 196:
			if ((ops[pc + 1] & 0xFF) != 132)
			{
				return 4;
			}
			return 6;
		case 185:
		case 186:
		case 200:
		case 201:
			return 5;
		case 170:
		{
			int num = (4 - (pc + 1) % 4) % 4;
			int num2 = pc + 1 + num;
			int num4 = (ops[num2 + 4] << 24) | (ops[num2 + 5] << 16) | (ops[num2 + 6] << 8) | ops[num2 + 7];
			int num5 = (ops[num2 + 8] << 24) | (ops[num2 + 9] << 16) | (ops[num2 + 10] << 8) | ops[num2 + 11];
			return 1 + num + 12 + (num5 - num4 + 1) * 4;
		}
		case 171:
		{
			int num = (4 - (pc + 1) % 4) % 4;
			int num2 = pc + 1 + num;
			int num3 = (ops[num2 + 4] << 24) | (ops[num2 + 5] << 16) | (ops[num2 + 6] << 8) | ops[num2 + 7];
			return 1 + num + 8 + num3 * 8;
		}
		default:
			return 1;
		}
	}

	private static string AccessStr(int flags, bool isClass)
	{
		StringBuilder stringBuilder = new StringBuilder();
		if ((flags & 1) != 0)
		{
			stringBuilder.Append("public ");
		}
		if ((flags & 2) != 0)
		{
			stringBuilder.Append("private ");
		}
		if ((flags & 4) != 0)
		{
			stringBuilder.Append("protected ");
		}
		if ((flags & 8) != 0)
		{
			stringBuilder.Append("static ");
		}
		if ((flags & 0x10) != 0)
		{
			stringBuilder.Append("final ");
		}
		if (!isClass && (flags & 0x20) != 0)
		{
			stringBuilder.Append("synchronized ");
		}
		if ((flags & 0x40) != 0 && !isClass)
		{
			stringBuilder.Append("bridge ");
		}
		if ((flags & 0x80) != 0 && !isClass)
		{
			stringBuilder.Append("varargs ");
		}
		if ((flags & 0x100) != 0)
		{
			stringBuilder.Append("native ");
		}
		if ((flags & 0x200) != 0 && isClass)
		{
			stringBuilder.Append("interface ");
		}
		if ((flags & 0x400) != 0)
		{
			stringBuilder.Append("abstract ");
		}
		return stringBuilder.ToString();
	}

	private static string FormatMethod(string name, string desc)
	{
		int num = desc.IndexOf(')');
		if (num < 0)
		{
			return name + desc;
		}
		int num2 = num + 1;
		string value = ClassFile.ParseType(desc.Substring(num2, desc.Length - num2));
		string value2 = ClassFile.ParseParams(desc.Substring(1, num - 1));
		return $"{value} {name}({value2})";
	}
}
