using System.Collections.Generic;

namespace YiupiModchecker;

internal class MemberInfo
{
	public int Flags;

	public string Name = "";

	public string Desc = "";

	public List<AttrInfo> Attrs = new List<AttrInfo>();

	public CodeAttr? Code;
}
