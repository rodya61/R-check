namespace YiupiModchecker;

internal class CpMethodHandle(int kind, int idx) : CpEntry()
{
	public int Kind = kind;

	public int RefIdx = idx;
}
