using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace YiupiModchecker;

internal class DarkMenuRenderer : ToolStripProfessionalRenderer
{
	public DarkMenuRenderer()
		: base(new DarkColorTable())
	{
	}

	protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
	{
		Graphics graphics = e.Graphics;
		Rectangle rectangle = new Rectangle(2, 1, e.Item.Width - 4, e.Item.Height - 2);
		if (e.Item.Selected && e.Item.Enabled)
		{
			using var brush = new SolidBrush(C.NavActive);
			using var path = C.RoundRect(rectangle, 4);
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			graphics.FillPath(brush, path);
			return;
		}
		using SolidBrush brush2 = new SolidBrush(C.Card);
		graphics.FillRectangle(brush2, rectangle);
	}

	protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
	{
		using SolidBrush brush = new SolidBrush(C.Card);
		e.Graphics.FillRectangle(brush, e.AffectedBounds);
	}

	protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
	{
		Rectangle rect = new Rectangle(0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
		using Pen pen = new Pen(C.Border);
		e.Graphics.DrawRectangle(pen, rect);
	}

	protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
	{
		int num = e.Item.Height / 2;
		using Pen pen = new Pen(C.Border);
		e.Graphics.DrawLine(pen, 8, num, e.Item.Width - 8, num);
	}

	protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
	{
		e.TextColor = (e.Item.Enabled ? C.T1 : C.T2);
		base.OnRenderItemText(e);
	}
}
