using System.Windows.Forms;

namespace YiupiModchecker;

internal class BackdropTable : TableLayoutPanel
{
	public BackdropTable()
	{
		DoubleBuffered = true;
		base.ResizeRedraw = true;
		BackColor = C.Bg;
	}

	protected override void OnPaintBackground(PaintEventArgs e)
	{
		C.PaintBackdrop(e.Graphics, this);
	}

	protected override void OnControlAdded(ControlEventArgs e)
	{
		base.OnControlAdded(e);
		BackdropHost.MakeTransparent(e.Control);
	}
}
