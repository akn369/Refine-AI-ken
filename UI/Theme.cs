using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace AIken.Refine.UI
{
	public static class Theme
	{
		public static readonly Color Accent = Hex("#FF5A1F");

		public static readonly Color AccentHover = Hex("#FF6D38");

		public static readonly Color AccentDown = Hex("#E8501A");

		public static readonly Color Text = Hex("#ECEDF0");

		public static readonly Color Bg = Hex("#131418");

		public static readonly Color Surf = Hex("#1A1B20");

		public static readonly Color Surf2 = Hex("#1E2026");

		public static readonly Color Line = Hex("#22242A");

		public static readonly Color Border = Hex("#26282E");

		public static readonly Color Border2 = Hex("#2E3139");

		public static readonly Color Border3 = Hex("#3A3D46");

		public static readonly Color Muted = Hex("#9A9DA6");

		public static readonly Color Dim = Hex("#6C6F78");

		public static readonly Color Soft = Hex("#C9CBD1");

		public static readonly Color Off = Hex("#5A5D66");

		public static readonly Color Viewer = Hex("#0E0F12");

		public static readonly Color Green = Hex("#4CC38A");

		public static readonly Color Red = Hex("#FF6B6B");

		public static readonly Color Amber = Hex("#E0B050");

		public static readonly Color Ghost = Hex("#262830");

		public static readonly Color Final = Hex("#8A8D96");

		public static readonly Color TileOn = Hex("#2F1C19");

		public static readonly Color ChipInk = Hex("#FFB088");

		public static readonly Color HistOn = Hex("#2C201F");

		public static readonly Color LinkInk = Hex("#FF8A5C");

		public static float Scale = 1f;

		private static FontFamily head;

		private static readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>();

		private static PrivateFontCollection pfc;

		public static FontFamily HeadFamily
		{
			get
			{
				if (head != null)
				{
					return head;
				}
				try
				{
					FontFamily fontFamily = new InstalledFontCollection().Families.FirstOrDefault((FontFamily x) => x.Name == "Space Grotesk");
					if (fontFamily != null)
					{
						head = fontFamily;
						return head;
					}
				}
				catch (Exception)
				{
				}
				try
				{
					string text = Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? "", "fonts", "SpaceGrotesk-Medium.ttf");
					if (File.Exists(text))
					{
						pfc = new PrivateFontCollection();
						pfc.AddFontFile(text);
						if (pfc.Families.Length != 0)
						{
							head = pfc.Families[0];
						}
					}
				}
				catch (Exception)
				{
					head = null;
				}
				if (head == null)
				{
					try
					{
						head = new FontFamily("Segoe UI Semibold");
					}
					catch (Exception)
					{
						head = FontFamily.GenericSansSerif;
					}
				}
				return head;
			}
		}

		public static Color Hex(string h)
		{
			h = h.TrimStart('#');
			return Color.FromArgb(int.Parse(h.Substring(0, 2), NumberStyles.HexNumber), int.Parse(h.Substring(2, 2), NumberStyles.HexNumber), int.Parse(h.Substring(4, 2), NumberStyles.HexNumber));
		}

		public static int Px(float v)
		{
			return (int)Math.Round(v * Scale);
		}

		public static float Pf(float v)
		{
			return v * Scale;
		}

		public static void Init(Control c)
		{
			try
			{
				using (Graphics graphics = c.CreateGraphics())
				{
					Scale = Math.Max(1f, graphics.DpiX / 96f);
				}
			}
			catch (Exception)
			{
				Scale = 1f;
			}
			fonts.Clear();
		}

		private static FontFamily BodyFamily(bool semi)
		{
			try
			{
				return new FontFamily(semi ? "Segoe UI Semibold" : "Segoe UI");
			}
			catch (Exception)
			{
				return FontFamily.GenericSansSerif;
			}
		}

		public static Font Body(float px = 13f, bool semi = false)
		{
			string key = "b" + px + semi;
			if (!fonts.TryGetValue(key, out var value))
			{
				FontFamily fontFamily = BodyFamily(semi);
				FontStyle style = ((semi && fontFamily.Name != "Segoe UI Semibold") ? FontStyle.Bold : FontStyle.Regular);
				value = new Font(fontFamily, Pf(px), style, GraphicsUnit.Pixel);
				fonts[key] = value;
			}
			return value;
		}

		public static Font Head(float px)
		{
			string key = "h" + px;
			if (!fonts.TryGetValue(key, out var value))
			{
				value = new Font(HeadFamily, Pf(px), FontStyle.Regular, GraphicsUnit.Pixel);
				fonts[key] = value;
			}
			return value;
		}

		public static GraphicsPath Round(RectangleF r, float rad)
		{
			GraphicsPath graphicsPath = new GraphicsPath();
			rad = Math.Max(0.5f, Math.Min(rad, Math.Min(r.Width, r.Height) / 2f));
			float num = rad * 2f;
			graphicsPath.AddArc(r.X, r.Y, num, num, 180f, 90f);
			graphicsPath.AddArc(r.Right - num, r.Y, num, num, 270f, 90f);
			graphicsPath.AddArc(r.Right - num, r.Bottom - num, num, num, 0f, 90f);
			graphicsPath.AddArc(r.X, r.Bottom - num, num, num, 90f, 90f);
			graphicsPath.CloseFigure();
			return graphicsPath;
		}

		public static void FillRound(Graphics g, RectangleF r, float rad, Color fill, Color? border = null, float bw = 1f)
		{
			g.SmoothingMode = SmoothingMode.AntiAlias;
			using (GraphicsPath path = Round(new RectangleF(r.X + bw / 2f, r.Y + bw / 2f, r.Width - bw, r.Height - bw), rad))
			{
				if (fill.A > 0)
				{
					using (SolidBrush brush = new SolidBrush(fill))
					{
						g.FillPath(brush, path);
					}
				}
				if (border.HasValue && border.Value.A > 0)
				{
					using (Pen pen = new Pen(border.Value, bw))
					{
						g.DrawPath(pen, path);
						return;
					}
				}
			}
		}

		public static void Draw(Graphics g, string text, Font f, Color c, Rectangle r, TextFormatFlags flags)
		{
			TextRenderer.DrawText(g, text ?? "", f, r, c, flags | TextFormatFlags.NoPrefix);
		}

		public static void HeadText(Graphics g, string text, Font f, Color c, RectangleF r, StringAlignment h = StringAlignment.Near, StringAlignment v = StringAlignment.Center, bool trim = true)
		{
			g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
			using (SolidBrush brush = new SolidBrush(c))
			{
				using (StringFormat stringFormat = new StringFormat(StringFormat.GenericTypographic)
				{
					Alignment = h,
					LineAlignment = v,
					Trimming = (trim ? StringTrimming.EllipsisCharacter : StringTrimming.None)
				})
				{
					stringFormat.FormatFlags |= StringFormatFlags.NoWrap;
					if (!trim)
					{
						stringFormat.FormatFlags |= StringFormatFlags.NoClip;
					}
					g.DrawString(text ?? "", f, brush, r, stringFormat);
				}
			}
		}

		public static SizeF MeasureHead(Graphics g, string text, Font f)
		{
			TextRenderingHint textRenderingHint = g.TextRenderingHint;
			g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
			try
			{
				using (StringFormat stringFormat = new StringFormat(StringFormat.GenericTypographic))
				{
					stringFormat.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoWrap;
					SizeF sizeF = g.MeasureString(text ?? "", f, 10000, stringFormat);
					return new SizeF(sizeF.Width + Pf(3f), sizeF.Height);
				}
			}
			finally
			{
				g.TextRenderingHint = textRenderingHint;
			}
		}
	}
}
