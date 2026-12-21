using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace AIken.Refine.UI
{
	public static class Icons
	{
		public static readonly Dictionary<string, string> Paths = new Dictionary<string, string>
		{
			{ "camera", "M4 8h3l2-3h6l2 3h3v11H4z M8.5 13a3.5 3.5 0 1 0 7 0a3.5 3.5 0 1 0 -7 0" },
			{ "paste", "M8 4h8a2 2 0 0 1 2 2v13a2 2 0 0 1 -2 2h-8a2 2 0 0 1 -2 -2v-13a2 2 0 0 1 2 -2z M9 4h6v3H9z" },
			{ "folder", "M3 7h6l2 2h10v10H3z" },
			{ "expand", "M4 9V4h5M20 9V4h-5M4 15v5h5M20 15v5h-5" },
			{ "image", "M5 5h14a2 2 0 0 1 2 2v10a2 2 0 0 1 -2 2h-14a2 2 0 0 1 -2 -2v-10a2 2 0 0 1 2 -2z M3 16l5-5 4 4 3-3 6 6 M14 9.5a1.5 1.5 0 1 0 3 0a1.5 1.5 0 1 0 -3 0" },
			{ "down", "M6 9l6 6 6-6" },
			{ "up", "M6 15l6-6 6 6" },
			{ "eye", "M2 12s3.5-7 10-7 10 7 10 7-3.5 7-10 7S2 12 2 12z M9 12a3 3 0 1 0 6 0a3 3 0 1 0 -6 0" },
			{ "close", "M7 7l10 10M17 7L7 17" },
			{ "handle", "M9 6l-6 6 6 6M15 6l6 6-6 6" },
			{ "ninguno", "M5 12a7 7 0 1 0 14 0a7 7 0 1 0 -14 0M7 17L17 7" },
			{ "selva", "M5 19c0-8 6-13 14-14c-1 8-6 14-14 14zM5 19l8-8" },
			{ "andino", "M2 19l7-11l4 6l3-4l6 9z" },
			{ "desierto", "M2 17c4-5 8-5 12 0M10 17c3-3 7-4 12-1M17 6a2 2 0 1 0 0.1 0" },
			{ "playa", "M2 15c2 2 4 2 6 0s4-2 6 0s4 2 6 0M2 19c2 2 4 2 6 0s4-2 6 0s4 2 6 0M12 4v7M12 4c-3 0-5 2-5 3M12 4c3 0 5 2 5 3" },
			{ "hielo", "M12 3v18M4.2 7.5l15.6 9M4.2 16.5l15.6-9M9 4l3 2l3-2M9 20l3-2l3 2" },
			{ "cam_pie", "M10.2 4.6a1.8 1.8 0 1 0 3.6 0a1.8 1.8 0 1 0 -3.6 0 M12 8v6 M8.5 10.6l3.5-1.8 3.5 1.8 M9.6 20l2.4-6 2.4 6 M4 21h16" },
			{ "cam_elevada", "M2.5 7.5c2-2.4 4-3.5 6.5-3.5s4.5 1.1 6.5 3.5c-2 2.4-4 3.5-6.5 3.5s-4.5-1.1-6.5-3.5z M7.8 7.5a1.2 1.2 0 1 0 2.4 0a1.2 1.2 0 1 0 -2.4 0 M12.5 12.5l6.5 6.5 M14.5 19.5h5v-5" },
			{ "cam_dron", "M9.5 9.5h5v5h-5z M9.5 9.5L6.6 6.6 M14.5 9.5l2.9-2.9 M9.5 14.5l-2.9 2.9 M14.5 14.5l2.9 2.9 M2.6 5a2.4 2.4 0 1 0 4.8 0a2.4 2.4 0 1 0 -4.8 0 M16.6 5a2.4 2.4 0 1 0 4.8 0a2.4 2.4 0 1 0 -4.8 0 M2.6 19a2.4 2.4 0 1 0 4.8 0a2.4 2.4 0 1 0 -4.8 0 M16.6 19a2.4 2.4 0 1 0 4.8 0a2.4 2.4 0 1 0 -4.8 0" },
			{ "refresh", "M19 12a7 7 0 1 1 -2.05 -4.95 M19 4v4h-4" },
			{ "urbano", "M3 20V10l5-3v13M8 20V5l7-2v17M15 20V9l6 2v9M2 20h20" }
		};

		private static readonly Dictionary<string, GraphicsPath> cache = new Dictionary<string, GraphicsPath>();

		public static GraphicsPath Get(string d)
		{
			if (!cache.TryGetValue(d, out var value))
			{
				value = SvgPath.Parse(d);
				cache[d] = value;
			}
			return value;
		}

		public static void Draw(Graphics g, string nameOrPath, RectangleF r, Color c, float stroke = 1.6f, float box = 24f, bool fill = false)
		{
			if (!Paths.TryGetValue(nameOrPath, out var value))
			{
				value = nameOrPath;
			}
			using (GraphicsPath graphicsPath = (GraphicsPath)Get(value).Clone())
			{
				using (Matrix matrix = new Matrix())
				{
					float num = Math.Min(r.Width, r.Height) / box;
					matrix.Translate(r.X + (r.Width - box * num) / 2f, r.Y + (r.Height - box * num) / 2f);
					matrix.Scale(num, num);
					graphicsPath.Transform(matrix);
					g.SmoothingMode = SmoothingMode.AntiAlias;
					if (fill)
					{
						using (SolidBrush brush = new SolidBrush(c))
						{
							g.FillPath(brush, graphicsPath);
							return;
						}
					}
					using (Pen pen = new Pen(c, Math.Max(1f, stroke * num))
					{
						LineJoin = LineJoin.Round,
						StartCap = LineCap.Round,
						EndCap = LineCap.Round
					})
					{
						g.DrawPath(pen, graphicsPath);
					}
				}
			}
		}

		public static void Logo(Graphics g, RectangleF r, Color light)
		{
			Draw(g, "M28 8 H16 a8 8 0 0 0 -8 8 v32 a8 8 0 0 0 8 8 H28 Z", r, light, 5f, 64f);
			Draw(g, "M34 6 H48 a10 10 0 0 1 10 10 v32 a10 10 0 0 1 -10 10 H34 Z", r, Theme.Accent, 1f, 64f, fill: true);
		}

		public static void Face(Graphics g, RectangleF r, string kind, float angle, bool quiet)
		{
			GraphicsState gstate = g.Save();
			g.SmoothingMode = SmoothingMode.AntiAlias;
			float num = r.Width / 24f;
			g.TranslateTransform(r.X, r.Y);
			g.ScaleTransform(num, num);
			float width = (quiet ? 1.8f : 1.9f);
			switch (kind)
			{
			case "queue":
			{
				using (Pen pen2 = new Pen(quiet ? Color.FromArgb(204, Theme.Muted) : Theme.Text, width)
				{
					StartCap = LineCap.Round,
					EndCap = LineCap.Round
				})
				{
					g.DrawEllipse(pen2, 3, 3, 18, 18);
					g.DrawLine(pen2, 12f, 12f, 12f, 8.2f);
					g.TranslateTransform(12f, 12f);
					g.RotateTransform(angle);
					g.DrawLine(pen2, 0f, 0f, 3.6f, 0f);
				}
				break;
			}
			case "run":
			case "done":
			case "error":
			{
				bool flag = kind == "error";
				Color color = (flag ? Theme.Red : Theme.Accent);
				if (kind == "run" && quiet)
				{
					color = Color.FromArgb(191, color);
				}
				if (kind == "run")
				{
					g.TranslateTransform(12f, 12f);
					g.RotateTransform(angle);
					g.TranslateTransform(-12f, -12f);
				}
				using (Pen pen = new Pen(color, width)
				{
					StartCap = LineCap.Round,
					EndCap = LineCap.Round
				})
				{
					using (SolidBrush brush = new SolidBrush(color))
					{
						g.DrawEllipse(pen, 3, 3, 18, 18);
						g.FillEllipse(brush, 8.1f, 9.1f, 1.8f, 1.8f);
						g.FillEllipse(brush, 14.1f, 9.1f, 1.8f, 1.8f);
						if (flag)
						{
							g.DrawBezier(pen, 8.5f, 16.2f, 10.4f, 13.9f, 13.6f, 13.9f, 15.5f, 16.2f);
						}
						else
						{
							g.DrawBezier(pen, 8.5f, 14f, 10.4f, 16.3f, 13.6f, 16.3f, 15.5f, 14f);
						}
					}
				}
				break;
			}
			}
			g.Restore(gstate);
		}
	}
}
