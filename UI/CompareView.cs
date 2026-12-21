using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace AIken.Refine.UI
{
	public class CompareView : Control
	{
		private Image before;

		private Image after;

		private float split = 0.5f;

		private bool drag;

		public string Mode = "compare";

		public string Placeholder = "Aquí aparecerá tu render";

		public string SubPlaceholder = "Captura la vista o pega una imagen para empezar";

		public bool BusyVisible;

		public string BusyKind = "queue";

		public string BusyTitle = "";

		public string BusyTime = "";

		public string BusyText = "";

		public float BusyProgress = 0.05f;

		public string ErrorText;

		private RectangleF errClose;

		private RectangleF errCopy;

		private readonly Timer timer = new Timer
		{
			Interval = 50
		};

		private readonly Stopwatch sw = Stopwatch.StartNew();

		private Bitmap sb;

		private Bitmap sa;

		private Size cacheSize;

		public bool HasImages => after != null;

		public bool Both
		{
			get
			{
				if (before != null)
				{
					return after != null;
				}
				return false;
			}
		}

		public bool Empty
		{
			get
			{
				if (before == null)
				{
					return after == null;
				}
				return false;
			}
		}

		public Image Before => before;

		public Image After => after;

		public float Split
		{
			get
			{
				return split;
			}
			set
			{
				split = Math.Max(0f, Math.Min(1f, value));
				Invalidate();
			}
		}

		private string Shown
		{
			get
			{
				if (!Both)
				{
					if (after == null)
					{
						if (before == null)
						{
							return "none";
						}
						return "before";
					}
					return "after";
				}
				return Mode;
			}
		}

		private RectangleF Target
		{
			get
			{
				Image image = after ?? before;
				if (image == null)
				{
					return new RectangleF(0f, 0f, base.Width, base.Height);
				}
				double num = Math.Min((double)base.Width / (double)image.Width, (double)base.Height / (double)image.Height);
				float num2 = (float)((double)image.Width * num);
				float num3 = (float)((double)image.Height * num);
				return new RectangleF(((float)base.Width - num2) / 2f, ((float)base.Height - num3) / 2f, num2, num3);
			}
		}

		public event Action ErrorClosed;

		public event Action CopyDetail;

		public CompareView()
		{
			SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, value: true);
			BackColor = Theme.Viewer;
			timer.Tick += delegate
			{
				if (BusyVisible)
				{
					RectangleF value = BusyRect();
					value.Inflate(2f, 2f);
					Invalidate(Rectangle.Round(value));
				}
			};
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				timer.Dispose();
				ClearCache();
				if (before != null)
				{
					before.Dispose();
				}
				if (after != null)
				{
					after.Dispose();
				}
			}
			base.Dispose(disposing);
		}

		public void SetImages(string beforePath, string afterPath)
		{
			SetImages(Util.LoadImage(beforePath), Util.LoadImage(afterPath));
		}

		public void SetImages(Image b, Image a)
		{
			if (before != null && before != b)
			{
				before.Dispose();
			}
			if (after != null && after != a)
			{
				after.Dispose();
			}
			before = b;
			after = a;
			split = 0.5f;
			ClearCache();
			Invalidate();
		}

		private void ClearCache()
		{
			if (sb != null)
			{
				sb.Dispose();
			}
			if (sa != null)
			{
				sa.Dispose();
			}
			sb = (sa = null);
			cacheSize = Size.Empty;
		}

		private Bitmap Scaled(Image img, Size size, ref Bitmap slot)
		{
			if (img == null)
			{
				return null;
			}
			if (slot != null && cacheSize == size)
			{
				return slot;
			}
			if (cacheSize != size)
			{
				ClearCache();
				cacheSize = size;
			}
			Bitmap bitmap = new Bitmap(Math.Max(1, size.Width), Math.Max(1, size.Height), PixelFormat.Format32bppPArgb);
			using (Graphics graphics = Graphics.FromImage(bitmap))
			{
				graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
				graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
				graphics.DrawImage(img, new Rectangle(0, 0, bitmap.Width, bitmap.Height));
			}
			slot = bitmap;
			return bitmap;
		}

		protected override void OnResize(EventArgs e)
		{
			base.OnResize(e);
			ClearCache();
		}

		public void ShowBusy(bool on)
		{
			BusyVisible = on;
			timer.Enabled = on;
			Invalidate();
		}

		public void ShowError(string text)
		{
			ErrorText = text;
			Invalidate();
		}

		private void Pill(Graphics g, string text, float x, float y, bool right)
		{
			Font font = Theme.Body(11.5f, semi: true);
			int num = TextRenderer.MeasureText(text, font).Width + Theme.Px(18f);
			int num2 = Theme.Px(22f);
			RectangleF rectangleF = new RectangleF(right ? (x - (float)num) : x, y - (float)num2, num, num2);
			Theme.FillRound(g, rectangleF, (float)num2 / 2f, Color.FromArgb(184, 14, 15, 18));
			Theme.Draw(g, text, font, Theme.Text, Rectangle.Round(rectangleF), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics graphics = e.Graphics;
			graphics.Clear(BackColor);
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			graphics.InterpolationMode = InterpolationMode.HighQualityBilinear;
			string shown = Shown;
			if (shown == "none")
			{
				float num = Theme.Pf(56f);
				float num2 = (float)base.Height / 2f;
				GraphicsState gstate = graphics.Save();
				Icons.Logo(graphics, new RectangleF(((float)base.Width - num) / 2f, num2 - num - Theme.Pf(6f), num, num), Color.FromArgb(46, Theme.Muted));
				graphics.Restore(gstate);
				Theme.Draw(graphics, Placeholder, Theme.Body(14f), Theme.Muted, new Rectangle(0, (int)num2 + Theme.Px(6f), base.Width, Theme.Px(22f)), TextFormatFlags.HorizontalCenter);
				Theme.Draw(graphics, SubPlaceholder, Theme.Body(12f), Theme.Dim, new Rectangle(0, (int)num2 + Theme.Px(30f), base.Width, Theme.Px(20f)), TextFormatFlags.HorizontalCenter);
			}
			else
			{
				RectangleF target = Target;
				Rectangle rectangle = Rectangle.Round(target);
				Size size = rectangle.Size;
				Bitmap image = Scaled(before, size, ref sb);
				Bitmap image2 = Scaled(after, size, ref sa);
				using (GraphicsPath clip = Theme.Round(target, Theme.Pf(14f)))
				{
					graphics.SetClip(clip);
					using (SolidBrush brush = new SolidBrush(Color.Black))
					{
						graphics.FillRectangle(brush, target);
					}
					if (shown == "before")
					{
						graphics.DrawImageUnscaled(image, rectangle.X, rectangle.Y);
					}
					else if (shown == "after")
					{
						graphics.DrawImageUnscaled(image2, rectangle.X, rectangle.Y);
					}
					else
					{
						float num3 = target.X + target.Width * split;
						graphics.DrawImageUnscaled(image, rectangle.X, rectangle.Y);
						graphics.SetClip(new RectangleF(num3, target.Y, target.Right - num3, target.Height), CombineMode.Intersect);
						graphics.DrawImageUnscaled(image2, rectangle.X, rectangle.Y);
						graphics.SetClip(clip);
						using (SolidBrush brush2 = new SolidBrush(Theme.Accent))
						{
							graphics.FillRectangle(brush2, num3 - Theme.Pf(1f), target.Y, Theme.Pf(2f), target.Height);
						}
						float num4 = Theme.Pf(17f);
						float num5 = target.Y + target.Height / 2f;
						using (SolidBrush brush3 = new SolidBrush(Theme.Accent))
						{
							graphics.FillEllipse(brush3, num3 - num4, num5 - num4, 2f * num4, 2f * num4);
						}
						float num6 = Theme.Pf(16f);
						Icons.Draw(graphics, "handle", new RectangleF(num3 - num6 / 2f, num5 - num6 / 2f, num6, num6), Theme.Bg, 2.2f);
					}
					graphics.ResetClip();
				}
				if (Both)
				{
					float y = target.Bottom - Theme.Pf(14f);
					if (shown == "compare")
					{
						Pill(graphics, "Antes", target.X + Theme.Pf(14f), y, right: false);
						Pill(graphics, "Después", target.Right - Theme.Pf(14f), y, right: true);
					}
					else
					{
						Pill(graphics, (shown == "before") ? "Antes" : "Después", target.X + Theme.Pf(14f), y, right: false);
					}
				}
			}
			if (BusyVisible)
			{
				DrawBusy(graphics);
			}
			if (!string.IsNullOrEmpty(ErrorText))
			{
				DrawError(graphics);
			}
		}

		private RectangleF BusyRect()
		{
			RectangleF target = Target;
			float num = Math.Min(Math.Max(Theme.Pf(320f), target.Width * 0.42f), target.Width * 0.8f);
			float num2 = Theme.Pf(62f);
			return new RectangleF(target.X + (target.Width - num) / 2f, target.Bottom - Theme.Pf(16f) - num2, num, num2);
		}

		private void DrawBusy(Graphics g)
		{
			RectangleF r = BusyRect();
			Theme.FillRound(g, r, Theme.Pf(12f), Color.FromArgb(158, 19, 20, 24), Color.FromArgb(15, 255, 255, 255));
			float num = Theme.Pf(14f);
			float num2 = Theme.Pf(18f);
			float num3 = (float)sw.Elapsed.TotalSeconds;
			Icons.Face(g, new RectangleF(r.X + num, r.Y + (r.Height - num2) / 2f, num2, num2), (BusyKind == "run") ? "run" : "queue", (BusyKind == "run") ? (num3 / 3f * 360f % 360f) : (num3 / 2.4f * 360f % 360f), quiet: true);
			float num4 = r.X + num + num2 + Theme.Pf(10f);
			float num5 = r.Right - num - num4;
			Font font = Theme.Body(13f, semi: true);
			Font f = Theme.Body(12f);
			int height = TextRenderer.MeasureText("Ag", font).Height;
			float num6 = r.Y + Theme.Pf(8f);
			Theme.Draw(g, BusyTitle, font, Theme.Text, new Rectangle((int)num4, (int)num6, (int)num5, height), TextFormatFlags.EndEllipsis);
			Theme.Draw(g, BusyTime, Theme.Body(), Theme.Muted, new Rectangle((int)num4, (int)num6, (int)num5, height), TextFormatFlags.Right);
			float num7 = num6 + (float)height + Theme.Pf(5f);
			float num8 = Theme.Pf(4f);
			Theme.FillRound(g, new RectangleF(num4, num7, num5, num8), num8 / 2f, Theme.Border2);
			if (BusyProgress >= 0f)
			{
				Theme.FillRound(g, new RectangleF(num4, num7, Math.Max(num8, num5 * Math.Min(1f, BusyProgress)), num8), num8 / 2f, Theme.Accent);
			}
			else
			{
				float num9 = num5 * 0.3f;
				float num10 = num3 % 1.2f / 1.2f * (num5 + num9) - num9;
				RectangleF r2 = RectangleF.Intersect(new RectangleF(num4 + num10, num7, num9, num8), new RectangleF(num4, num7, num5, num8));
				if (r2.Width > 0f)
				{
					Theme.FillRound(g, r2, num8 / 2f, Theme.Accent);
				}
			}
			Theme.Draw(g, BusyText, f, Theme.Muted, new Rectangle((int)num4, (int)(num7 + num8 + Theme.Pf(5f)), (int)num5, Theme.Px(18f)), TextFormatFlags.EndEllipsis);
		}

		private void DrawError(Graphics g)
		{
			RectangleF target = Target;
			float num = Math.Min(Math.Max(Theme.Pf(420f), target.Width * 0.5f), target.Width * 0.86f);
			float num2 = Theme.Pf(16f);
			float num3 = Theme.Pf(34f);
			float num4 = num2 + num3 + Theme.Pf(14f);
			Font font = Theme.Body(12f);
			Font font2 = Theme.Body(13f, semi: true);
			int width = (int)(num - num4 - Theme.Pf(36f));
			int height = TextRenderer.MeasureText(ErrorText, font, new Size(width, int.MaxValue), TextFormatFlags.WordBreak).Height;
			int height2 = TextRenderer.MeasureText("Ag", font2).Height;
			float num5 = Theme.Pf(12f) * 2f + (float)height2 + Theme.Pf(3f) + (float)height + Theme.Pf(4f) + Theme.Pf(18f);
			RectangleF r = new RectangleF(target.X + (target.Width - num) / 2f, target.Bottom - Theme.Pf(18f) - num5, num, num5);
			Theme.FillRound(g, r, Theme.Pf(14f), Color.FromArgb(240, 36, 16, 18), Theme.Hex("#7A2A2E"));
			Icons.Face(g, new RectangleF(r.X + num2, r.Y + (r.Height - num3) / 2f, num3, num3), "error", 0f, quiet: false);
			float num6 = r.X + num4;
			float num7 = r.Y + Theme.Pf(12f);
			Theme.Draw(g, "No se pudo generar", font2, Theme.Hex("#FFB3B3"), new Rectangle((int)num6, (int)num7, width, height2), TextFormatFlags.Default);
			num7 += (float)height2 + Theme.Pf(3f);
			Theme.Draw(g, ErrorText, font, Theme.Hex("#E6C2C2"), new Rectangle((int)num6, (int)num7, width, height), TextFormatFlags.WordBreak);
			num7 += (float)height + Theme.Pf(4f);
			int width2 = TextRenderer.MeasureText("Copiar detalle", font).Width;
			errCopy = new RectangleF(num6, num7, width2, Theme.Pf(18f));
			Theme.Draw(g, "Copiar detalle", font, Theme.LinkInk, Rectangle.Round(errCopy), TextFormatFlags.VerticalCenter);
			float num8 = Theme.Pf(14f);
			errClose = new RectangleF(r.Right - Theme.Pf(10f) - Theme.Pf(22f), r.Y + Theme.Pf(8f), Theme.Pf(22f), Theme.Pf(22f));
			Icons.Draw(g, "close", new RectangleF(errClose.X + (errClose.Width - num8) / 2f, errClose.Y + (errClose.Height - num8) / 2f, num8, num8), Theme.Hex("#E6C2C2"), 2f);
		}

		private void MoveSplit(MouseEventArgs e)
		{
			RectangleF target = Target;
			if (target.Width > 0f)
			{
				Split = ((float)e.X - target.X) / target.Width;
			}
		}

		protected override void OnMouseDown(MouseEventArgs e)
		{
			base.OnMouseDown(e);
			if (!string.IsNullOrEmpty(ErrorText))
			{
				if (errClose.Contains(e.Location))
				{
					ErrorText = null;
					Invalidate();
					if (this.ErrorClosed != null)
					{
						this.ErrorClosed();
					}
					return;
				}
				if (errCopy.Contains(e.Location))
				{
					if (this.CopyDetail != null)
					{
						this.CopyDetail();
					}
					return;
				}
			}
			if (e.Button == MouseButtons.Left && Shown == "compare")
			{
				drag = true;
				MoveSplit(e);
			}
		}

		protected override void OnMouseMove(MouseEventArgs e)
		{
			base.OnMouseMove(e);
			bool flag = !string.IsNullOrEmpty(ErrorText) && (errClose.Contains(e.Location) || errCopy.Contains(e.Location));
			Cursor = (flag ? Cursors.Hand : ((Shown == "compare") ? Cursors.SizeWE : Cursors.Default));
			if (drag && e.Button == MouseButtons.Left)
			{
				MoveSplit(e);
			}
		}

		protected override void OnMouseUp(MouseEventArgs e)
		{
			base.OnMouseUp(e);
			drag = false;
		}
	}
}
