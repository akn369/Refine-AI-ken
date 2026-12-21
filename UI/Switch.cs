using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AIken.Refine.UI
{
	public class Switch : Control
	{
		private bool on;

		public bool Checked
		{
			get
			{
				return on;
			}
			set
			{
				if (on != value)
				{
					on = value;
					Invalidate();
					if (this.CheckedChanged != null)
					{
						this.CheckedChanged(this, EventArgs.Empty);
					}
				}
			}
		}

		public event EventHandler CheckedChanged;

		public Switch()
		{
			SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable | ControlStyles.SupportsTransparentBackColor | ControlStyles.UserPaint, value: true);
			base.Size = new Size(Theme.Px(38f), Theme.Px(22f));
			Cursor = Cursors.Hand;
		}

		protected override void OnClick(EventArgs e)
		{
			base.OnClick(e);
			Checked = !Checked;
		}

		protected override void OnKeyDown(KeyEventArgs e)
		{
			base.OnKeyDown(e);
			if (e.KeyCode == Keys.Space)
			{
				Checked = !Checked;
			}
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics graphics = e.Graphics;
			Theme.FillRound(graphics, new RectangleF(0f, 0f, base.Width, base.Height), (float)base.Height / 2f, on ? Theme.Accent : Theme.Border3);
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			float num = Theme.Pf(16f);
			float num2 = Theme.Pf(3f);
			using (SolidBrush brush = new SolidBrush(Color.White))
			{
				graphics.FillEllipse(brush, on ? ((float)base.Width - num2 - num) : num2, num2, num, num);
			}
		}
	}
}
