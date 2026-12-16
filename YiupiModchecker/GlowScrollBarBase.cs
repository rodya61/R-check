using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace YiupiModchecker;

internal abstract class GlowScrollBarBase : Control
{
	protected readonly Control Target;

	private bool _drag;

	private int _dragOff;

	private readonly Timer _syncTimer;

	protected abstract int Bar { get; }

	protected abstract int WmScroll { get; }

	protected abstract bool Vertical { get; }

	protected abstract int TrackSize { get; }

	protected abstract int ThumbPos { get; }

	protected abstract int ThumbLength { get; }

	protected bool Scrollable { get; private set; }

	protected GlowScrollBarBase(Control target)
	{
		Target = target;
		SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, value: true);
		BackColor = C.Card;
		Cursor = Cursors.Hand;
		target.HandleCreated += delegate
		{
			HideNative();
		};
		target.Disposed += delegate
		{
			Dispose();
		};
		target.MouseWheel += OnTargetMouseWheel;
		_syncTimer = new Timer
		{
			Interval = 80
		};
		_syncTimer.Tick += delegate
		{
			SyncFromTarget();
		};
		_syncTimer.Start();
		base.MouseDown += OnMouseDown;
		base.MouseMove += OnMouseMove;
		base.MouseUp += delegate
		{
			_drag = false;
		};
		base.MouseLeave += delegate
		{
			if (!_drag)
			{
				Invalidate();
			}
		};
	}

	protected override void OnPaintBackground(PaintEventArgs pevent)
	{
		C.PaintParentBackground(pevent.Graphics, this);
	}

	protected abstract void SetThumbPos(int pos);

	protected abstract void SetThumbLength(int len);

	protected abstract Rectangle ThumbRect(int trackLen, int thumbLen, int thumbPos);

	private void HideNative()
	{
		if (Target.IsHandleCreated)
		{
			NativeScroll.ShowScrollBar(Target.Handle, Vertical ? 1 : 0, bShow: false);
		}
	}

	protected NativeScroll.SCROLLINFO ReadInfo()
	{
		NativeScroll.SCROLLINFO lpsi = new NativeScroll.SCROLLINFO
		{
			cbSize = (uint)Marshal.SizeOf<NativeScroll.SCROLLINFO>(),
			fMask = 23u
		};
		if (Target.IsHandleCreated)
		{
			NativeScroll.GetScrollInfo(Target.Handle, Bar, ref lpsi);
		}
		return lpsi;
	}

	protected void SyncFromTarget()
	{
		if (Target.IsHandleCreated)
		{
			HideNative();
			NativeScroll.SCROLLINFO sCROLLINFO = ReadInfo();
			int num = Math.Max(0, sCROLLINFO.nMax - sCROLLINFO.nMin + 1);
			int num2 = Math.Max(1, sCROLLINFO.nPage);
			int num3 = Math.Max(1, TrackSize - 4);
			Control target = Target;
			bool flag = ((target is TextBoxBase textBoxBase) ? (textBoxBase.TextLength == 0) : ((target is TreeView treeView) ? (treeView.Nodes.Count == 0) : (target is ListView listView && listView.Items.Count == 0)));
			bool flag2 = flag;
			Scrollable = !flag2 && num > num2;
			int num4 = ((num <= num2) ? num3 : Math.Max(24, (int)((long)num2 * (long)num3 / num)));
			SetThumbLength(num4);
			int num5 = Math.Max(1, num - num2);
			int thumbPos = (int)((num5 > 0) ? ((long)(sCROLLINFO.nPos - sCROLLINFO.nMin) * (long)(num3 - num4) / num5) : 0);
			SetThumbPos(thumbPos);
			Invalidate();
		}
	}

	private void OnTargetMouseWheel(object? sender, MouseEventArgs e)
	{
		if (Target.IsHandleCreated)
		{
			int num = ((e.Delta > 0) ? (-3) : 3);
			int num2 = ((Vertical ? (num >= 0) : (num >= 0)) ? 1 : 0);
			for (int i = 0; i < Math.Abs(num); i++)
			{
				NativeScroll.SendMessage(Target.Handle, WmScroll, num2, IntPtr.Zero);
			}
			SyncFromTarget();
		}
	}

	private void OnMouseDown(object? sender, MouseEventArgs e)
	{
		if (e.Button != MouseButtons.Left)
		{
			return;
		}
		int trackLen = Math.Max(1, TrackSize - 4);
		int thumbLength = ThumbLength;
		int thumbPos = ThumbPos;
		Rectangle rectangle = ThumbRect(trackLen, thumbLength, thumbPos);
		if (rectangle.Contains(e.Location))
		{
			_drag = true;
			_dragOff = (Vertical ? (e.Y - rectangle.Y) : (e.X - rectangle.X));
			return;
		}
		int num = (Vertical ? e.Y : e.X);
		int num2 = thumbPos + thumbLength / 2;
		int num3 = Math.Max(1, ReadInfo().nPage / 4);
		if (num < num2)
		{
			ScrollBy(-num3);
		}
		else
		{
			ScrollBy(num3);
		}
	}

	private void OnMouseMove(object? sender, MouseEventArgs e)
	{
		if (_drag && Target.IsHandleCreated)
		{
			int num = Math.Max(1, TrackSize - 4);
			int thumbLength = ThumbLength;
			int val = (Vertical ? e.Y : e.X) - _dragOff;
			val = Math.Max(0, Math.Min(num - thumbLength, val));
			SetThumbPos(val);
			NativeScroll.SCROLLINFO lpsi = ReadInfo();
			int num2 = Math.Max(0, lpsi.nMax - lpsi.nMin + 1);
			int num3 = Math.Max(1, lpsi.nPage);
			int num4 = Math.Max(0, num2 - num3);
			int num5 = ((num4 <= 0) ? lpsi.nMin : (lpsi.nMin + (int)((long)val * (long)num4 / Math.Max(1, num - thumbLength))));
			lpsi.fMask = 20u;
			lpsi.nPos = (lpsi.nTrackPos = num5);
			NativeScroll.SetScrollInfo(Target.Handle, Bar, ref lpsi, redraw: true);
			NativeScroll.SendMessage(Target.Handle, WmScroll, NativeScroll.MakeWParam(4, num5), IntPtr.Zero);
			Invalidate();
		}
	}

	private void ScrollBy(int delta)
	{
		NativeScroll.SCROLLINFO lpsi = ReadInfo();
		lpsi.nPos = Math.Max(lpsi.nMin, Math.Min(lpsi.nMax, lpsi.nPos + delta));
		lpsi.fMask = 4u;
		NativeScroll.SetScrollInfo(Target.Handle, Bar, ref lpsi, redraw: true);
		NativeScroll.SendMessage(Target.Handle, WmScroll, NativeScroll.MakeWParam(4, lpsi.nPos), IntPtr.Zero);
		SyncFromTarget();
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		if (!Scrollable)
		{
			return;
		}
		Graphics graphics = e.Graphics;
		graphics.SmoothingMode = SmoothingMode.AntiAlias;
		int trackLen = Math.Max(1, TrackSize - 4);
		int thumbLen = Math.Max(24, ThumbLength);
		int thumbPos = ThumbPos;
		Rectangle rectangle = ThumbRect(trackLen, thumbLen, thumbPos);
		using SolidBrush brush = new SolidBrush(C.Border);
		if (Vertical)
		{
			graphics.FillRectangle(brush, base.Width - 8, 2, 6, base.Height - 4);
		}
		else
		{
			graphics.FillRectangle(brush, 2, base.Height - 8, base.Width - 4, 6);
		}
		using SolidBrush brush2 = new SolidBrush(C.Faint);
		using GraphicsPath path = Rounded(rectangle, 3);
		graphics.FillPath(brush2, path);
	}

	private static GraphicsPath Rounded(Rectangle r, int rad)
	{
		GraphicsPath graphicsPath = new GraphicsPath();
		if (r.Width < 2 || r.Height < 2)
		{
			graphicsPath.AddRectangle(r);
			return graphicsPath;
		}
		int num = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
		graphicsPath.AddArc(r.X, r.Y, num, num, 180f, 90f);
		graphicsPath.AddArc(r.Right - num, r.Y, num, num, 270f, 90f);
		graphicsPath.AddArc(r.Right - num, r.Bottom - num, num, num, 0f, 90f);
		graphicsPath.AddArc(r.X, r.Bottom - num, num, num, 90f, 90f);
		graphicsPath.CloseFigure();
		return graphicsPath;
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing)
		{
			_syncTimer.Dispose();
		}
		base.Dispose(disposing);
	}
}
