using System.Drawing;
using System.Windows.Forms;

namespace AIken.Refine.UI
{
	public class Lbl : Label
	{
		public Lbl(string text, float px = 13f, Color? ink = null)
		{
			Text = text;
			AutoSize = true;
			Font = Theme.Body(px);
			ForeColor = ink ?? Theme.Soft;
			BackColor = Color.Transparent;
			base.UseMnemonic = false;
		}
	}
}
