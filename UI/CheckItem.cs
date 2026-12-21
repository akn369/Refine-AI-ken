using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace AIken.Refine.UI
{
	public class CheckItem : Control
	{
		private bool on;

		private bool hover;

		public bool Radio;

		public new Font Font;

		public Color Ink = Theme.Text;

		public string Group;

		public bool Checked
		{
			get
			{
				return on;
			}
			set
			{
				if (on == value)
				{
					return;
				}
				on = value;
				if (on && Radio && base.Parent != null)
				{
					foreach (CheckItem item in AllRadios())
					{
						if (item != this)
						{
							item.Checked = false;
						}
					}
				}
				Invalidate();
				if (this.CheckedChanged != null)
				{
					this.CheckedChanged(this, EventArgs.Empty);
				}
			}
		}

		public event EventHandler CheckedChanged;

		public CheckItem(string text, bool radio = false)
		{
			Text = text;
			Radio = radio;
			SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable | ControlStyles.SupportsTransparentBackColor | ControlStyles.UserPaint, value: true);
			Cursor = Cursors.Hand;
			base.Height = Theme.Px(22f);
			base.Width = TextRenderer.MeasureText(text, Theme.Body()).Width + Theme.Px(30f);
		}

		private IEnumerable<CheckItem> AllRadios()
		{
			return from c in Walk(base.TopLevelControl ?? base.Parent).OfType<CheckItem>()
				where c.Radio && c.Group == Group
				select c;
		}

		private static IEnumerable<Control> Walk(Control c)
		{
			yield return c;
			foreach (Control control in c.Controls)
			{
				foreach (Control item in Walk(control))
				{
					yield return item;
				}
			}
		}

		protected override void OnClick(EventArgs e)
		{
			base.OnClick(e);
			if (base.Enabled)
			{
				if (Radio)
				{
					Checked = true;
				}
				else
				{
					Checked = !Checked;
				}
			}
		}

		protected override void OnMouseEnter(EventArgs e)
		{
			base.OnMouseEnter(e);
			hover = true;
			Invalidate();
		}

		protected override void OnMouseLeave(EventArgs e)
		{
			base.OnMouseLeave(e);
			hover = false;
			Invalidate();
		}

		protected override void OnEnabledChanged(EventArgs e)
		{
			base.OnEnabledChanged(e);
			Invalidate();
		}

		protected override void OnKeyDown(KeyEventArgs e)
		{
			base.OnKeyDown(e);
			if (e.KeyCode == Keys.Space)
			{
				OnClick(EventArgs.Empty);
			}
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics graphics = e.Graphics;
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			float num = Theme.Pf(16f);
			float y = ((float)base.Height - num) / 2f;
			RectangleF rectangleF = new RectangleF(0.5f, y, num, num);
			bool enabled = base.Enabled;
			Color color = ((!on) ? (enabled ? Theme.Bg : Theme.Hex("#16171B")) : (enabled ? Theme.Accent : Theme.Hex("#3A2A24")));
			Color color2 = ((!on) ? ((!enabled) ? Theme.Border : (hover ? Theme.Soft : Theme.Border3)) : (enabled ? Theme.Accent : Theme.Hex("#5A3A2E")));
			if (Radio)
			{
				using (SolidBrush brush = new SolidBrush(color))
				{
					graphics.FillEllipse(brush, rectangleF);
				}
				using (Pen pen = new Pen(color2, 1.2f))
				{
					graphics.DrawEllipse(pen, rectangleF);
				}
				if (on)
				{
					using (SolidBrush brush2 = new SolidBrush(enabled ? Theme.Bg : Theme.Final))
					{
						graphics.FillEllipse(brush2, rectangleF.X + num / 2f - Theme.Pf(3f), rectangleF.Y + num / 2f - Theme.Pf(3f), Theme.Pf(6f), Theme.Pf(6f));
					}
				}
			}
			else
			{
				Theme.FillRound(graphics, rectangleF, Theme.Pf(4f), color, color2, 1.2f);
				if (on)
				{
					using (Pen pen2 = new Pen(enabled ? Theme.Bg : Theme.Final, Theme.Pf(1.9f))
					{
						StartCap = LineCap.Round,
						EndCap = LineCap.Round,
						LineJoin = LineJoin.Round
					})
					{
						graphics.DrawLines(pen2, new PointF[3]
						{
							new PointF(rectangleF.X + num * 0.29f, rectangleF.Y + num * 0.52f),
							new PointF(rectangleF.X + num * 0.44f, rectangleF.Y + num * 0.66f),
							new PointF(rectangleF.X + num * 0.71f, rectangleF.Y + num * 0.35f)
						});
					}
				}
			}
			Theme.Draw(graphics, Text, Font ?? Theme.Body(), enabled ? Ink : Theme.Off, new Rectangle(Theme.Px(24f), 0, base.Width - Theme.Px(24f), base.Height), TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
		}
	}
}
