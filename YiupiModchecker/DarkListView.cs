using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace YiupiModchecker;

internal class DarkListView : ListView
{
	private sealed class HeaderGapFiller : NativeWindow
	{
		private struct RECT
		{
			public int Left;

			public int Top;

			public int Right;

			public int Bottom;
		}

		private readonly DarkListView _lv;

		private const int WM_ERASEBKGND = 20;

		private const int WM_PAINT = 15;

		[DllImport("user32.dll")]
		private static extern bool GetClientRect(nint hWnd, out RECT lpRect);

		public HeaderGapFiller(DarkListView lv)
		{
			_lv = lv;
		}

		protected override void WndProc(ref Message m)
		{
			if (m.Msg == 20)
			{
				if (GetClientRect(base.Handle, out var lpRect))
				{
					using Graphics graphics = Graphics.FromHdc(m.WParam);
					graphics.FillRectangle(C.HeaderBgBrush, lpRect.Left, lpRect.Top, lpRect.Right - lpRect.Left, lpRect.Bottom - lpRect.Top);
				}
				m.Result = 1;
				return;
			}
			base.WndProc(ref m);
			if (m.Msg != 15 || !GetClientRect(base.Handle, out var lpRect2))
			{
				return;
			}
			int height = lpRect2.Bottom - lpRect2.Top;
			using Graphics g = Graphics.FromHwnd(base.Handle);
			_lv.FillRightGap(g, height, C.HeaderBg);
		}
	}

	private const int LVM_GETHEADER = 4127;

	private const int LVM_SETEXTENDEDLISTVIEWSTYLE = 4150;

	private const int LVS_EX_DOUBLEBUFFER = 65536;

	private const int SB_HORZ = 0;

	private HeaderGapFiller? _headerFiller;

	[DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
	private static extern int SetWindowTheme(nint hwnd, string pszSubAppName, string? pszSubIdList);

	[DllImport("user32.dll")]
	private static extern nint SendMessage(nint hWnd, int msg, nint wParam, nint lParam);

	[DllImport("user32.dll")]
	private static extern bool ShowScrollBar(nint hWnd, int wBar, bool bShow);

	public DarkListView()
	{
		DoubleBuffered = true;
		SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, value: true);
	}

	protected override void OnHandleCreated(EventArgs e)
	{
		base.OnHandleCreated(e);
		try
		{
			SetWindowTheme(base.Handle, "DarkMode_Explorer", null);
			nint num = SendMessage(base.Handle, 4127, IntPtr.Zero, IntPtr.Zero);
			if (num != IntPtr.Zero)
			{
				SetWindowTheme(num, "DarkMode_Explorer", null);
				_headerFiller = new HeaderGapFiller(this);
				_headerFiller.AssignHandle(num);
			}
			SendMessage(base.Handle, 4150, new IntPtr(65536), new IntPtr(65536));
			HideHorzScroll();
		}
		catch
		{
		}
	}

	internal void HideHorzScroll()
	{
		if (base.IsHandleCreated)
		{
			ShowScrollBar(base.Handle, 0, bShow: false);
		}
	}

	protected override void OnResize(EventArgs e)
	{
		base.OnResize(e);
		HideHorzScroll();
	}

	protected override void OnHandleDestroyed(EventArgs e)
	{
		_headerFiller?.ReleaseHandle();
		_headerFiller = null;
		base.OnHandleDestroyed(e);
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		base.OnPaint(e);
		FillRightGap(e.Graphics, base.ClientSize.Height, C.Card);
	}

	internal void InvalidateHeader()
	{
		nint num = SendMessage(base.Handle, 4127, IntPtr.Zero, IntPtr.Zero);
		if (num != IntPtr.Zero)
		{
			InvalidateRect(num, IntPtr.Zero, bErase: true);
		}
	}

	[DllImport("user32.dll")]
	private static extern bool InvalidateRect(nint hWnd, nint lpRect, bool bErase);

	internal void FillRightGap(Graphics g, int height, Color bg)
	{
		if (base.Columns.Count == 0)
		{
			return;
		}
		int num = base.ClientSize.Width - C.ColumnTotalWidth(this);
		if (num > 0)
		{
			int x = C.ColumnTotalWidth(this);
			if (bg == C.Card)
			{
				g.FillRectangle(C.CardBrush, x, 0, num, height);
			}
			else if (bg == C.HeaderBg)
			{
				g.FillRectangle(C.HeaderBgBrush, x, 0, num, height);
			}
			else
			{
				g.FillRectangle(new SolidBrush(bg), x, 0, num, height);
			}
		}
	}
}
