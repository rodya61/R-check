using System.Drawing;
using System.Windows.Forms;

namespace YiupiModchecker;

internal static class BackdropHost
{
	public static void MakeTransparent(Control? c)
	{
		if ((c is Label || c is CheckBox || c is RadioButton) ? true : false)
		{
			c.BackColor = Color.Transparent;
		}
	}
}
