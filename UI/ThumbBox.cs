using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace AIken.Refine.UI
{
	public class ThumbBox : Control
	{
		private Image img;

		public ThumbBox(int w, int h)
		{
			SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, value: true);
			base.Size = new Size(Theme.Px(w), Theme.Px(h));
		}

		public void SetPath(string p)
		{
			if (img != null)
			{
				img.Dispose();
			}
			img = (File.Exists(p ?? "") ? Util.Cover(p, base.Width, base.Height, Theme.Pf(4f)) : null);
			Invalidate();
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			e.Graphics.Clear((base.Parent != null) ? base.Parent.BackColor : Theme.Bg);
			if (img != null)
			{
				e.Graphics.DrawImage(img, 0, 0, base.Width, base.Height);
			}
			else
			{
				Theme.FillRound(e.Graphics, new RectangleF(0f, 0f, base.Width, base.Height), Theme.Pf(4f), Theme.Hex("#2B3A2B"));
			}
		}
	}
}
