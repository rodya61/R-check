using System.Runtime.InteropServices;

namespace YiupiModchecker;

internal static class NativeScroll
{
	public struct SCROLLINFO
	{
		public uint cbSize;

		public uint fMask;

		public int nMin;

		public int nMax;

		public int nPage;

		public int nPos;

		public int nTrackPos;
	}

	public const int SB_HORZ = 0;

	public const int SB_VERT = 1;

	public const int SB_BOTH = 3;

	public const int WM_VSCROLL = 277;

	public const int WM_HSCROLL = 276;

	public const int SB_LINEUP = 0;

	public const int SB_LINEDOWN = 1;

	public const int SB_LINELEFT = 0;

	public const int SB_LINERIGHT = 1;

	public const int SB_THUMBTRACK = 5;

	public const int SB_THUMBPOSITION = 4;

	public const int SB_ENDSCROLL = 8;

	public const int SIF_RANGE = 1;

	public const int SIF_PAGE = 2;

	public const int SIF_POS = 4;

	public const int SIF_TRACKPOS = 16;

	public const int SIF_ALL = 23;

	[DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
	public static extern int SetWindowTheme(nint hwnd, string app, string? id);

	[DllImport("user32.dll")]
	public static extern bool ShowScrollBar(nint hWnd, int wBar, bool bShow);

	[DllImport("user32.dll")]
	public static extern int GetScrollInfo(nint hwnd, int nBar, ref SCROLLINFO lpsi);

	[DllImport("user32.dll")]
	public static extern int SetScrollInfo(nint hwnd, int nBar, ref SCROLLINFO lpsi, bool redraw);

	[DllImport("user32.dll")]
	public static extern nint SendMessage(nint hWnd, int msg, nint wParam, nint lParam);

	public static int MakeWParam(int lo, int hi)
	{
		return (hi << 16) | (lo & 0xFFFF);
	}
}
