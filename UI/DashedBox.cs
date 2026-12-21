using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AIken.Refine.UI
{
	public class DashedBox : HRow
	{
		public DashedBox(params Control[] items)
			: base(items)
		{
			SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, value: true);
			base.Padding = new Padding(Theme.Px(8f));
			MinHeight = Theme.Px(46f);
			BackColor = Theme.Bg;
		}

		protected override void OnLayout(LayoutEventArgs e)
		{
			int num = Theme.Px(8f);
			int num2 = 0;
			int num3 = 0;
			foreach (Control control3 in base.Controls)
			{
				if (Flex.IsShown(control3) && control3 != Grow)
				{
					num2 += control3.Width;
					num3++;
				}
			}
			if (Grow != null)
			{
				num3++;
			}
			int num4 = Math.Max(10, base.Width - 2 * num - num2 - Math.Max(0, num3 - 1) * Theme.Px(Gap));
			int num5 = num;
			foreach (Control control4 in base.Controls)
			{
				if (Flex.IsShown(control4))
				{
					int num6 = ((control4 == Grow) ? num4 : control4.Width);
					control4.SetBounds(num5, (base.Height - control4.Height) / 2, num6, control4.Height);
					num5 += num6 + Theme.Px(Gap);
				}
			}
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics graphics = e.Graphics;
			graphics.Clear((base.Parent != null) ? base.Parent.BackColor : Theme.Surf);
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			using (GraphicsPath path = Theme.Round(new RectangleF(0.5f, 0.5f, base.Width - 1, base.Height - 1), Theme.Pf(8f)))
			{
				using (SolidBrush brush = new SolidBrush(Theme.Bg))
				{
					graphics.FillPath(brush, path);
				}
				using (Pen pen = new Pen(Theme.Border3)
				{
					DashStyle = DashStyle.Dash
				})
				{
					graphics.DrawPath(pen, path);
				}
			}
		}
	}
}
