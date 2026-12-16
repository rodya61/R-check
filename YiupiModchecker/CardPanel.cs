using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace YiupiModchecker;

internal class CardPanel : Panel
{
	public int Radius { get; set; } = 8;

	public Color Fill { get; set; } = C.Card;

	public CardPanel()
	{
		DoubleBuffered = true;
		base.ResizeRedraw = true;
		BackColor = Color.Transparent;
	}

	protected override void OnPaintBackground(PaintEventArgs e)
	{
		C.PaintParentBackground(e.Graphics, this);
		if (Width < 3 || Height < 3) return;
		e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
		using var path = C.RoundRect(new Rectangle(0, 0, Width - 1, Height - 1), Radius);
		using var brush = new SolidBrush(Fill);
		using var border = new Pen(C.Border);
		e.Graphics.FillPath(brush, path);
		e.Graphics.DrawPath(border, path);
	}

	protected override void OnResize(EventArgs e)
	{
		base.OnResize(e);
		foreach (Control control in base.Controls)
		{
			ClipChild(control);
		}
	}

	protected override void OnControlAdded(ControlEventArgs e)
	{
		base.OnControlAdded(e);
		if (e.Control != null)
		{
			BackdropHost.MakeTransparent(e.Control);
			e.Control.Resize += ChildGeometryChanged;
			e.Control.LocationChanged += ChildGeometryChanged;
			ClipChild(e.Control);
		}
	}

	protected override void OnControlRemoved(ControlEventArgs e)
	{
		base.OnControlRemoved(e);
		if (e.Control != null)
		{
			e.Control.Resize -= ChildGeometryChanged;
			e.Control.LocationChanged -= ChildGeometryChanged;
			Region? region = e.Control.Region;
			e.Control.Region = null;
			region?.Dispose();
		}
	}

	private void ChildGeometryChanged(object? sender, EventArgs e)
	{
		if (sender is Control child)
		{
			ClipChild(child);
		}
	}

	private void ClipChild(Control child)
	{
		if (base.Width <= 2 || base.Height <= 2 || child.Width <= 0 || child.Height <= 0)
		{
			return;
		}
		int rad = Math.Max(1, Radius - 4);
		using GraphicsPath path = C.RoundRect(new Rectangle(4 - child.Left, 4 - child.Top, Math.Max(1, base.Width - 8), Math.Max(1, base.Height - 8)), rad);
		Region? region = child.Region;
		child.Region = new Region(path);
		region?.Dispose();
	}
}
