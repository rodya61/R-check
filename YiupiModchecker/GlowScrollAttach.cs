using System.Windows.Forms;

namespace YiupiModchecker;

internal static class GlowScrollAttach
{
	public static void AttachTree(Panel host, TreeView tree)
	{
		host.Controls.Add(tree);
		tree.Dock = DockStyle.Fill;
		host.Controls.Add(new GlowVScrollBar(tree));
		tree.HandleCreated += delegate
		{
			NativeScroll.ShowScrollBar(tree.Handle, 0, bShow: false);
		};
	}

	public static void AttachText(Panel host, RichTextBox box)
	{
		host.Controls.Add(box);
		box.Dock = DockStyle.Fill;
		box.ScrollBars = RichTextBoxScrollBars.None;
		host.Controls.Add(new GlowHScrollBar(box));
		host.Controls.Add(new GlowVScrollBar(box));
	}
}
