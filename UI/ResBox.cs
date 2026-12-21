using System.Drawing;
using System.Windows.Forms;

namespace AIken.Refine.UI
{
	public class ResBox : Panel, IFlex
	{
		public readonly BtnGroup Group = new BtnGroup();

		public ResBox()
		{
			SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, value: true);
			string[] array = new string[3] { "1K", "2K", "4K" };
			foreach (string text in array)
			{
				FlatBtn flatBtn = new FlatBtn(BtnKind.Res, text);
				Group.Add(flatBtn, text);
				base.Controls.Add(flatBtn);
			}
			base.Height = Theme.Px(38f);
		}

		public int MeasureHeight(int width)
		{
			return Theme.Px(38f);
		}

		protected override void OnLayout(LayoutEventArgs e)
		{
			int num = Theme.Px(3f);
			int num2 = Theme.Px(4f);
			float num3 = (float)(base.Width - 2 * num - 2 * num2) / 3f;
			for (int i = 0; i < base.Controls.Count; i++)
			{
				base.Controls[i].SetBounds((int)((float)num + (float)i * (num3 + (float)num2)), num, (int)num3, base.Height - 2 * num);
			}
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			e.Graphics.Clear((base.Parent != null) ? base.Parent.BackColor : Theme.Bg);
			Theme.FillRound(e.Graphics, new RectangleF(0f, 0f, base.Width, base.Height), Theme.Pf(10f), Theme.Surf, Theme.Border);
		}
	}
}
