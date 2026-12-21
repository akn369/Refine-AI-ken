using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AIken.Refine.UI
{
	public class HeaderBar : Control
	{
		public class CoinsPill : FlatBtn
		{
			private readonly HeaderBar bar;

			public CoinsPill(HeaderBar bar)
				: base(BtnKind.Secondary)
			{
				this.bar = bar;
			}

			protected override void OnPaint(PaintEventArgs e)
			{
				bar.PaintCoins(this, e);
			}
		}

		public class ReloadBtn : FlatBtn
		{
			private readonly Timer spin = new Timer
			{
				Interval = 33
			};

			private float angle;

			private bool spinning;

			private DateTime okUntil = DateTime.MinValue;

			private bool hot;

			public bool Spinning
			{
				get
				{
					return spinning;
				}
				set
				{
					spinning = value;
					if (value)
					{
						okUntil = DateTime.MinValue;
						spin.Start();
					}
					Invalidate();
				}
			}

			public bool ShowingOk
			{
				get
				{
					if (!spinning)
					{
						return DateTime.Now < okUntil;
					}
					return false;
				}
			}

			public ReloadBtn()
				: base(BtnKind.Secondary)
			{
				base.Size = new Size(Theme.Px(34f), Theme.Px(34f));
				base.AccessibleName = "Actualizar créditos";
				spin.Tick += delegate
				{
					if (spinning)
					{
						angle = (angle + 12f) % 360f;
					}
					else if (DateTime.Now > okUntil)
					{
						spin.Stop();
					}
					Invalidate();
				};
			}

			public void Stop(bool ok)
			{
				spinning = false;
				angle = 0f;
				if (ok)
				{
					okUntil = DateTime.Now.AddMilliseconds(1200.0);
					spin.Start();
				}
				Invalidate();
			}

			protected override void OnMouseEnter(EventArgs e)
			{
				hot = true;
				base.OnMouseEnter(e);
			}

			protected override void OnMouseLeave(EventArgs e)
			{
				hot = false;
				base.OnMouseLeave(e);
			}

			protected override void OnPaint(PaintEventArgs e)
			{
				Graphics graphics = e.Graphics;
				graphics.Clear((base.Parent != null) ? base.Parent.BackColor : Theme.Bg);
				graphics.SmoothingMode = SmoothingMode.AntiAlias;
				Theme.FillRound(graphics, new RectangleF(0f, 0f, base.Width, base.Height), (float)base.Height / 2f, Theme.Surf2, (hot && base.Enabled) ? Theme.Border3 : Theme.Border2);
				if (Focused && ShowFocusCues)
				{
					Theme.FillRound(graphics, new RectangleF(1f, 1f, base.Width - 2, base.Height - 2), (float)(base.Height - 2) / 2f, Color.Transparent, Color.FromArgb(120, Theme.Accent));
				}
				float num = Theme.Pf(16f);
				float num2 = (float)base.Width / 2f;
				float num3 = (float)base.Height / 2f;
				GraphicsState gstate = graphics.Save();
				if (spinning)
				{
					graphics.TranslateTransform(num2, num3);
					graphics.RotateTransform(angle);
					graphics.TranslateTransform(0f - num2, 0f - num3);
				}
				Color c = (ShowingOk ? Theme.Green : (spinning ? Theme.Accent : (hot ? Theme.Text : Theme.Soft)));
				Icons.Draw(graphics, "refresh", new RectangleF(num2 - num / 2f, num3 - num / 2f, num, num), c, 1.8f);
				graphics.Restore(gstate);
			}

			protected override void Dispose(bool disposing)
			{
				if (disposing)
				{
					spin.Dispose();
				}
				base.Dispose(disposing);
			}
		}

		public string Scene = "";

		public readonly CoinsPill Coins;

		public readonly ReloadBtn Reload;

		public readonly List<FlatBtn> Tabs = new List<FlatBtn>();

		public string CoinsBold = "";

		public string CoinsText = "…";

		public Color CoinsDot = Theme.Green;

		public string CoinsLine => (CoinsBold + " " + CoinsText).Trim();

		public HeaderBar()
		{
			SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, value: true);
			BackColor = Theme.Bg;
			base.Height = Theme.Px(60f);
			Coins = new CoinsPill(this);
			base.Controls.Add(Coins);
			Reload = new ReloadBtn();
			base.Controls.Add(Reload);
		}

		public void AddTab(FlatBtn b)
		{
			Tabs.Add(b);
			base.Controls.Add(b);
			PerformLayout();
		}

		public void SetCoins(Color dot, string bold, string text)
		{
			CoinsDot = dot;
			CoinsBold = bold ?? "";
			CoinsText = text ?? "";
			Font font = Theme.Body(13f, semi: true);
			Font font2 = Theme.Body();
			int width = Theme.Px(27f) + ((CoinsBold.Length > 0) ? (TextRenderer.MeasureText(CoinsBold, font).Width + Theme.Px(2f)) : 0) + TextRenderer.MeasureText(CoinsText, font2).Width + Theme.Px(10f);
			Coins.Size = new Size(width, Theme.Px(34f));
			PerformLayout();
			Coins.Invalidate();
		}

		private void PaintCoins(object s, PaintEventArgs e)
		{
			Graphics graphics = e.Graphics;
			graphics.Clear(BackColor);
			Theme.FillRound(graphics, new RectangleF(0f, 0f, Coins.Width, Coins.Height), (float)Coins.Height / 2f, Theme.Surf2, Theme.Border2);
			float num = Theme.Pf(7f);
			float num2 = Theme.Pf(12f);
			using (SolidBrush brush = new SolidBrush(CoinsDot))
			{
				graphics.SmoothingMode = SmoothingMode.AntiAlias;
				graphics.FillEllipse(brush, num2, ((float)Coins.Height - num) / 2f, num, num);
			}
			int num3 = (int)(num2 + num + Theme.Pf(8f));
			Font font = Theme.Body(13f, semi: true);
			Font f = Theme.Body();
			if (CoinsBold.Length > 0)
			{
				int width = TextRenderer.MeasureText(CoinsBold, font).Width;
				Theme.Draw(graphics, CoinsBold, font, Theme.Text, new Rectangle(num3, 0, width + 2, Coins.Height), TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
				num3 += width - Theme.Px(4f);
			}
			Theme.Draw(graphics, CoinsText, f, (CoinsBold.Length > 0) ? Theme.Muted : Theme.Text, new Rectangle(num3, 0, Coins.Width - num3, Coins.Height), TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
		}

		protected override void OnLayout(LayoutEventArgs e)
		{
			if (Coins != null && Reload != null)
			{
				int num = base.Width - Theme.Px(16f);
				for (int num2 = Tabs.Count - 1; num2 >= 0; num2--)
				{
					FlatBtn flatBtn = Tabs[num2];
					num -= flatBtn.Width;
					flatBtn.Location = new Point(num, (base.Height - flatBtn.Height) / 2);
					num -= Theme.Px(4f);
				}
				num -= Theme.Px(8f) + Reload.Width;
				Reload.Location = new Point(num, (base.Height - Reload.Height) / 2);
				num -= Theme.Px(6f) + Coins.Width;
				Coins.Location = new Point(num, (base.Height - Coins.Height) / 2);
			}
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics graphics = e.Graphics;
			graphics.Clear(BackColor);
			using (Pen pen = new Pen(Theme.Line))
			{
				graphics.DrawLine(pen, 0, base.Height - 1, base.Width, base.Height - 1);
			}
			float num = Theme.Pf(20f);
			float num2 = Theme.Pf(26f);
			float num3 = (float)base.Height / 2f;
			Icons.Logo(graphics, new RectangleF(num, num3 - num2 / 2f, num2, num2), Theme.Text);
			num += num2 + Theme.Pf(10f);
			Font f = Theme.Head(18f);
			Font font = Theme.Body(12f);
			SizeF sizeF = Theme.MeasureHead(graphics, "Refine AI", f);
			Theme.HeadText(graphics, "Refine AI", f, Theme.Text, new RectangleF(num, 0f, sizeF.Width + 4f, base.Height), StringAlignment.Near, StringAlignment.Center, trim: false);
			num += sizeF.Width + Theme.Pf(1f);
			int width = TextRenderer.MeasureText(".ken", font, Size.Empty, TextFormatFlags.NoPadding).Width;
			Theme.Draw(graphics, ".ken", font, Theme.Dim, new Rectangle((int)num, (int)(num3 - Theme.Pf(4f)), width + 2, Theme.Px(16f)), TextFormatFlags.NoPadding);
			num += (float)width + Theme.Pf(12f);
			Font font2 = Theme.Body(10f, semi: true);
			int num4 = TextRenderer.MeasureText("BETA", font2).Width + Theme.Px(8f);
			RectangleF rectangleF = new RectangleF(num, num3 - Theme.Pf(10f), num4, Theme.Pf(20f));
			Theme.FillRound(graphics, rectangleF, Theme.Pf(10f), Color.Transparent, Theme.Border3);
			Theme.Draw(graphics, "BETA", font2, Theme.Soft, Rectangle.Round(rectangleF), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
			num += (float)num4 + Theme.Pf(12f);
			Font f2 = Theme.Body();
			Theme.Draw(graphics, "/", f2, Theme.Dim, new Rectangle((int)num, 0, Theme.Px(12f), base.Height), TextFormatFlags.VerticalCenter);
			num += Theme.Pf(16f);
			int val = Math.Max(0, Coins.Left - (int)num - Theme.Px(16f));
			Theme.Draw(graphics, Scene, f2, Theme.Soft, new Rectangle((int)num, 0, Math.Min(val, Theme.Px(320f)), base.Height), TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
		}
	}
}
