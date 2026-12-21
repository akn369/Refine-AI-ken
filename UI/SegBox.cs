using System;
using System.Drawing;
using System.Windows.Forms;

namespace AIken.Refine.UI
{
	public class SegBox : Panel
	{
		public readonly BtnGroup Group = new BtnGroup();

		private readonly Color fill;

		private readonly Color border;

		private readonly int pad;

		public SegBox(BtnKind kind, Color fill, Color border, int pad, params string[][] items)
		{
			SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, value: true);
			this.fill = fill;
			this.border = border;
			this.pad = pad;
			foreach (string[] array in items)
			{
				FlatBtn flatBtn = ((array.Length > 2) ? new FlatBtn(kind, "", array[2])
				{
					IconSize = 17f,
					AccessibleName = array[1]
				} : new FlatBtn(kind, array[1]));
				if (array.Length > 2)
				{
					flatBtn.Size = new Size(Theme.Px(40f), Theme.Px(26f));
				}
				Group.Add(flatBtn, array[0]);
				base.Controls.Add(flatBtn);
			}
			int num = Theme.Px(pad);
			int num2 = 0;
			foreach (Control control in base.Controls)
			{
				control.Location = new Point(num, Theme.Px(pad));
				num += control.Width + Theme.Px(2f);
				num2 = Math.Max(num2, control.Height);
			}
			base.Size = new Size(num - Theme.Px(2f) + Theme.Px(pad), num2 + 2 * Theme.Px(pad));
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			e.Graphics.Clear((base.Parent != null) ? base.Parent.BackColor : Theme.Bg);
			Theme.FillRound(e.Graphics, new RectangleF(0f, 0f, base.Width, base.Height), (float)base.Height / 2f, fill, border);
		}

		protected override void OnParentBackColorChanged(EventArgs e)
		{
			base.OnParentBackColorChanged(e);
			Invalidate();
		}
	}
}
