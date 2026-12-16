using System;
using System.Collections.Generic;

namespace YiupiModchecker;

internal class CodeAttr
{
	public int MaxStack;

	public int MaxLocals;

	public byte[] Code = Array.Empty<byte>();

	public List<ExceptionEntry> Exceptions = new List<ExceptionEntry>();
}
