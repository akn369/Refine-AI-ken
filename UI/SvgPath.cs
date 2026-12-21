using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace AIken.Refine.UI
{
	public static class SvgPath
	{
		private static readonly Regex Tok = new Regex("[MmLlHhVvCcSsQqAaZz]|-?(?:\\d+\\.?\\d*|\\.\\d+)(?:[eE][-+]?\\d+)?");

		public static GraphicsPath Parse(string d)
		{
			GraphicsPath graphicsPath = new GraphicsPath();
			List<string> toks = (from Match m in Tok.Matches(d)
				select m.Value).ToList();
			int i = 0;
			char c = 'M';
			PointF pointF = PointF.Empty;
			PointF pointF2 = PointF.Empty;
			PointF pointF3 = PointF.Empty;
			bool flag = false;
			Func<float> func = () => float.Parse(toks[i++], CultureInfo.InvariantCulture);
			while (i < toks.Count)
			{
				if (char.IsLetter(toks[i][0]))
				{
					c = toks[i++][0];
				}
				bool flag2 = char.IsLower(c);
				PointF pointF4 = (flag2 ? pointF : PointF.Empty);
				switch (char.ToUpper(c))
				{
				case 'M':
					pointF = new PointF(pointF4.X + func(), pointF4.Y + func());
					graphicsPath.StartFigure();
					pointF2 = pointF;
					flag = true;
					pointF3 = pointF;
					c = (flag2 ? 'l' : 'L');
					break;
				case 'L':
				{
					PointF pointF14 = new PointF(pointF4.X + func(), pointF4.Y + func());
					graphicsPath.AddLine(pointF, pointF14);
					pointF = pointF14;
					pointF3 = pointF;
					break;
				}
				case 'H':
				{
					PointF pointF5 = new PointF((flag2 ? pointF.X : 0f) + func(), pointF.Y);
					graphicsPath.AddLine(pointF, pointF5);
					pointF = pointF5;
					pointF3 = pointF;
					break;
				}
				case 'V':
				{
					PointF pointF13 = new PointF(pointF.X, (flag2 ? pointF.Y : 0f) + func());
					graphicsPath.AddLine(pointF, pointF13);
					pointF = pointF13;
					pointF3 = pointF;
					break;
				}
				case 'C':
				{
					PointF pt2 = new PointF(pointF4.X + func(), pointF4.Y + func());
					PointF pointF11 = new PointF(pointF4.X + func(), pointF4.Y + func());
					PointF pointF12 = new PointF(pointF4.X + func(), pointF4.Y + func());
					graphicsPath.AddBezier(pointF, pt2, pointF11, pointF12);
					pointF3 = pointF11;
					pointF = pointF12;
					break;
				}
				case 'S':
				{
					PointF pt = new PointF(2f * pointF.X - pointF3.X, 2f * pointF.Y - pointF3.Y);
					PointF pointF9 = new PointF(pointF4.X + func(), pointF4.Y + func());
					PointF pointF10 = new PointF(pointF4.X + func(), pointF4.Y + func());
					graphicsPath.AddBezier(pointF, pt, pointF9, pointF10);
					pointF3 = pointF9;
					pointF = pointF10;
					break;
				}
				case 'Q':
				{
					PointF pointF7 = new PointF(pointF4.X + func(), pointF4.Y + func());
					PointF pointF8 = new PointF(pointF4.X + func(), pointF4.Y + func());
					graphicsPath.AddBezier(pointF, new PointF(pointF.X + 2f / 3f * (pointF7.X - pointF.X), pointF.Y + 2f / 3f * (pointF7.Y - pointF.Y)), new PointF(pointF8.X + 2f / 3f * (pointF7.X - pointF8.X), pointF8.Y + 2f / 3f * (pointF7.Y - pointF8.Y)), pointF8);
					pointF3 = pointF7;
					pointF = pointF8;
					break;
				}
				case 'A':
				{
					float rx = func();
					float ry = func();
					float rotDeg = func();
					bool large = func() != 0f;
					bool sweep = func() != 0f;
					PointF pointF6 = new PointF(pointF4.X + func(), pointF4.Y + func());
					Arc(graphicsPath, pointF, pointF6, rx, ry, rotDeg, large, sweep);
					pointF = pointF6;
					pointF3 = pointF;
					break;
				}
				case 'Z':
					if (flag)
					{
						graphicsPath.CloseFigure();
					}
					pointF = pointF2;
					pointF3 = pointF;
					flag = false;
					break;
				default:
					i++;
					break;
				}
			}
			return graphicsPath;
		}

		private static void Arc(GraphicsPath p, PointF a, PointF b, float rx, float ry, float rotDeg, bool large, bool sweep)
		{
			if (rx == 0f || ry == 0f)
			{
				p.AddLine(a, b);
				return;
			}
			double num = (double)rotDeg * Math.PI / 180.0;
			double cs = Math.Cos(num);
			double sn = Math.Sin(num);
			double num2 = (double)(a.X - b.X) / 2.0;
			double num3 = (double)(a.Y - b.Y) / 2.0;
			double num4 = cs * num2 + sn * num3;
			double num5 = (0.0 - sn) * num2 + cs * num3;
			double num6 = Math.Abs(rx);
			double num7 = Math.Abs(ry);
			double num8 = num4 * num4 / (num6 * num6) + num5 * num5 / (num7 * num7);
			if (num8 > 1.0)
			{
				num6 *= Math.Sqrt(num8);
				num7 *= Math.Sqrt(num8);
			}
			double num9 = num6 * num6 * num7 * num7 - num6 * num6 * num5 * num5 - num7 * num7 * num4 * num4;
			double num10 = num6 * num6 * num5 * num5 + num7 * num7 * num4 * num4;
			double num11 = Math.Sqrt(Math.Max(0.0, num9 / num10)) * (double)((large != sweep) ? 1 : (-1));
			double num12 = num11 * num6 * num5 / num7;
			double num13 = (0.0 - num11) * num7 * num4 / num6;
			double cx = cs * num12 - sn * num13 + (double)(a.X + b.X) / 2.0;
			double cy = sn * num12 + cs * num13 + (double)(a.Y + b.Y) / 2.0;
			Func<double, double, double, double, double> obj = (double ux, double uy, double vx, double vy) => Math.Atan2(ux * vy - uy * vx, ux * vx + uy * vy);
			double num14 = obj(1.0, 0.0, (num4 - num12) / num6, (num5 - num13) / num7);
			double num15 = obj((num4 - num12) / num6, (num5 - num13) / num7, (0.0 - num4 - num12) / num6, (0.0 - num5 - num13) / num7);
			if (!sweep && num15 > 0.0)
			{
				num15 -= Math.PI * 2.0;
			}
			else if (sweep && num15 < 0.0)
			{
				num15 += Math.PI * 2.0;
			}
			int num16 = (int)Math.Ceiling(Math.Abs(num15) / (Math.PI / 2.0));
			double num17 = num15 / (double)num16;
			double num18 = 1.3333333333333333 * Math.Tan(num17 / 4.0);
			PointF pt = a;
			for (int num19 = 0; num19 < num16; num19++)
			{
				double num20 = num14 + (double)num19 * num17;
				double num21 = num20 + num17;
				Func<double, double, PointF> func = (double ex, double ey) => new PointF((float)(cx + cs * ex - sn * ey), (float)(cy + sn * ex + cs * ey));
				double num22 = num6 * Math.Cos(num20);
				double num23 = num7 * Math.Sin(num20);
				double num24 = num6 * Math.Cos(num21);
				double num25 = num7 * Math.Sin(num21);
				PointF pt2 = func(num22 - num18 * num6 * Math.Sin(num20), num23 + num18 * num7 * Math.Cos(num20));
				PointF pt3 = func(num24 + num18 * num6 * Math.Sin(num21), num25 - num18 * num7 * Math.Cos(num21));
				PointF pointF = ((num19 == num16 - 1) ? b : func(num24, num25));
				p.AddBezier(pt, pt2, pt3, pointF);
				pt = pointF;
			}
		}
	}
}
