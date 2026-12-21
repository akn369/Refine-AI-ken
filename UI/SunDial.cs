using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AIken.Refine.UI
{
	public class SunDial : Control, IFlex
	{
		private int hour = 10;

		private bool active = true;

		private const float VW = 320f;

		private const float VH = 112f;

		public int Hour
		{
			get
			{
				return hour;
			}
			set
			{
				int num = Math.Max(0, Math.Min(23, value));
				if (num != hour)
				{
					hour = num;
					Invalidate();
					if (this.HourChanged != null)
					{
						this.HourChanged(num);
					}
				}
			}
		}

		public bool Active
		{
			get
			{
				return active;
			}
			set
			{
				active = value;
				Invalidate();
			}
		}

		public event Action<int> HourChanged;

		public SunDial()
		{
			SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, value: true);
			base.Height = Theme.Px(112f);
			Cursor = Cursors.Hand;
		}

		public int MeasureHeight(int width)
		{
			return Theme.Px(112f);
		}

		private void Xf(out float s, out float ox, out float oy)
		{
			s = Math.Min((float)base.Width / 320f, (float)base.Height / 112f);
			ox = ((float)base.Width - 320f * s) / 2f;
			oy = ((float)base.Height - 112f * s) / 2f;
		}

		public PointF ToWidget(float x, float y)
		{
			Xf(out var s, out var ox, out var oy);
			return new PointF(ox + x * s, oy + y * s);
		}

		private static void SunPos(int h, out float x, out float y, out double t)
		{
			t = ((h >= 5 && h <= 19) ? ((double)(h - 5) / 14.0) : 0.5);
			double num = Math.PI * (1.0 - t);
			x = (float)(160.0 + 130.0 * Math.Cos(num));
			y = (float)(100.0 - 84.0 * Math.Sin(num));
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics graphics = e.Graphics;
			graphics.Clear((base.Parent != null) ? base.Parent.BackColor : Theme.Surf);
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			Xf(out var s, out var ox, out var oy);
			GraphicsState gstate = graphics.Save();
			graphics.TranslateTransform(ox, oy);
			graphics.ScaleTransform(s, s);
			int num = Refine.MomentForHour(hour);
			using (Pen pen = new Pen(Theme.Border2, 1f))
			{
				graphics.DrawLine(pen, 12, 100, 308, 100);
			}
			RectangleF rect = new RectangleF(30f, 16f, 260f, 168f);
			using (Pen pen2 = new Pen(Theme.Border2, 6f)
			{
				StartCap = LineCap.Round,
				EndCap = LineCap.Round
			})
			{
				graphics.DrawArc(pen2, rect, 180f, 180f);
			}
			SunPos(hour, out var x, out var y, out var t);
			if (num != 6 && t > 0.001)
			{
				using (Pen pen3 = new Pen(Theme.Accent, 6f)
				{
					StartCap = LineCap.Round,
					EndCap = LineCap.Round
				})
				{
					graphics.DrawArc(pen3, rect, 180f, (float)(180.0 * t));
				}
			}
			using (Font font = new Font(Theme.Body(10f).FontFamily, 9.5f, GraphicsUnit.Pixel))
			{
				using (SolidBrush brush = new SolidBrush(Theme.Dim))
				{
					using (StringFormat format = new StringFormat
					{
						Alignment = StringAlignment.Center,
						LineAlignment = StringAlignment.Center
					})
					{
						var array = new[]
						{
							new
							{
								X = 30f,
								T = "5 h"
							},
							new
							{
								X = 160f,
								T = "12 h"
							},
							new
							{
								X = 290f,
								T = "19 h"
							}
						};
						foreach (var anon in array)
						{
							graphics.DrawString(anon.T, font, brush, new RectangleF(anon.X - 20f, 102f, 40f, 12f), format);
						}
					}
				}
			}
			graphics.TranslateTransform(x, y);
			int num3;
			Color color;
			if (num < 5)
			{
				float num2 = (float)(0.6 + 0.75 * Math.Sin(Math.PI * Math.Min(1.0, Math.Max(0.0, t))));
				graphics.ScaleTransform(num2, num2);
				if (num != 0)
				{
					num3 = ((num == 4) ? 1 : 0);
					if (num3 == 0)
					{
						color = Theme.Accent;
						goto IL_02c9;
					}
				}
				else
				{
					num3 = 1;
				}
				color = Theme.Hex("#FF7A3D");
				goto IL_02c9;
			}
			using (SolidBrush brush2 = new SolidBrush(Color.FromArgb(18, 236, 237, 240)))
			{
				graphics.FillEllipse(brush2, -14, -14, 28, 28);
			}
			using (GraphicsPath graphicsPath = new GraphicsPath())
			{
				using (GraphicsPath graphicsPath2 = new GraphicsPath())
				{
					using (new Region())
					{
						graphicsPath.AddEllipse(-8.5f, -8.5f, 17f, 17f);
						graphicsPath2.AddEllipse(-2.2000003f, -10f, 13.6f, 13.6f);
						Region region = new Region(graphicsPath);
						region.Exclude(graphicsPath2);
						using (SolidBrush brush3 = new SolidBrush(Theme.Text))
						{
							graphics.FillRegion(brush3, region);
						}
						region.Dispose();
					}
				}
			}
			goto IL_04d6;
			IL_02c9:
			Color color2 = color;
			using (SolidBrush brush4 = new SolidBrush((num3 != 0) ? Color.FromArgb(56, 255, 122, 61) : Color.FromArgb(36, 255, 90, 31)))
			{
				graphics.FillEllipse(brush4, -15, -15, 30, 30);
			}
			using (Pen pen4 = new Pen(color2, 1.8f)
			{
				StartCap = LineCap.Round,
				EndCap = LineCap.Round
			})
			{
				for (int j = 0; j < 8; j++)
				{
					double num4 = (double)j * Math.PI / 4.0;
					graphics.DrawLine(pen4, (float)(9.5 * Math.Cos(num4)), (float)(9.5 * Math.Sin(num4)), (float)(12.5 * Math.Cos(num4)), (float)(12.5 * Math.Sin(num4)));
				}
			}
			using (SolidBrush brush5 = new SolidBrush(color2))
			{
				graphics.FillEllipse(brush5, -6.5f, -6.5f, 13f, 13f);
			}
			goto IL_04d6;
			IL_04d6:
			graphics.Restore(gstate);
		}

		public void PickAt(Point pt)
		{
			if (active)
			{
				Xf(out var s, out var ox, out var oy);
				double num = ((float)pt.X - ox) / s;
				double num2 = ((float)pt.Y - oy) / s;
				double num3 = Math.Atan2(100.0 - num2, (num - 160.0) / 1.5476190476190477);
				Hour = ((!(num3 < 0.0)) ? ((int)Math.Round(5.0 + (1.0 - num3 / Math.PI) * 14.0)) : ((num > 160.0) ? 21 : 4));
			}
		}

		protected override void OnMouseDown(MouseEventArgs e)
		{
			base.OnMouseDown(e);
			Focus();
			PickAt(e.Location);
		}

		protected override void OnMouseMove(MouseEventArgs e)
		{
			base.OnMouseMove(e);
			if (e.Button == MouseButtons.Left)
			{
				PickAt(e.Location);
			}
		}

		protected override void OnMouseWheel(MouseEventArgs e)
		{
			base.OnMouseWheel(e);
			if (active)
			{
				Hour = hour + ((e.Delta > 0) ? 1 : (-1));
			}
			if (e is HandledMouseEventArgs e2)
			{
				e2.Handled = true;
			}
		}

		protected override bool IsInputKey(Keys k)
		{
			if (k != Keys.Left && k != Keys.Right)
			{
				return base.IsInputKey(k);
			}
			return true;
		}

		protected override void OnKeyDown(KeyEventArgs e)
		{
			base.OnKeyDown(e);
			if (active)
			{
				if (e.KeyCode == Keys.Right || e.KeyCode == Keys.Up)
				{
					Hour = hour + 1;
				}
				else if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Down)
				{
					Hour = hour - 1;
				}
			}
		}
	}
}
