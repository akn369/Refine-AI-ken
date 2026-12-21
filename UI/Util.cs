using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace AIken.Refine.UI
{
	public static class Util
	{
		public static Image LoadImage(string path)
		{
			try
			{
				if (string.IsNullOrEmpty(path) || !File.Exists(path))
				{
					return null;
				}
				using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
				{
					using (Image original = Image.FromStream(stream))
					{
						return new Bitmap(original);
					}
				}
			}
			catch (Exception)
			{
				return null;
			}
		}

		public static Image Cover(string path, int w, int h, float radius)
		{
			using (Image image = LoadImage(path))
			{
				if (image == null)
				{
					return null;
				}
				Bitmap bitmap = new Bitmap(Math.Max(1, w), Math.Max(1, h), PixelFormat.Format32bppArgb);
				using (Graphics graphics = Graphics.FromImage(bitmap))
				{
					graphics.SmoothingMode = SmoothingMode.AntiAlias;
					graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
					double num = Math.Max((double)w / (double)image.Width, (double)h / (double)image.Height);
					float num2 = (float)((double)image.Width * num);
					float num3 = (float)((double)image.Height * num);
					using (GraphicsPath clip = Theme.Round(new RectangleF(0f, 0f, w, h), radius))
					{
						graphics.SetClip(clip);
					}
					graphics.DrawImage(image, ((float)w - num2) / 2f, ((float)h - num3) / 2f, num2, num3);
				}
				return bitmap;
			}
		}

		public static Size? ImageSize(string path)
		{
			using (Image image = LoadImage(path))
			{
				return image?.Size;
			}
		}

		public static void Open(string target)
		{
			try
			{
				Process.Start(new ProcessStartInfo(target)
				{
					UseShellExecute = true
				});
			}
			catch (Exception)
			{
			}
		}

		public static string ShrinkIfNeeded(string path)
		{
			if (new FileInfo(path).Length <= 9437184)
			{
				return path;
			}
			using (Image image = LoadImage(path))
			{
				if (image == null)
				{
					throw new RHException("No se pudo abrir la imagen");
				}
				ImageCodecInfo encoder = ImageCodecInfo.GetImageEncoders().First((ImageCodecInfo c) => c.FormatID == ImageFormat.Jpeg.Guid);
				string text = Path.Combine(Refine.TmpDir, "refine_upload_" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".jpg");
				long[] array = new long[4] { 95L, 90L, 85L, 80L };
				foreach (long value in array)
				{
					EncoderParameters encoderParameters = new EncoderParameters(1);
					encoderParameters.Param[0] = new EncoderParameter(Encoder.Quality, value);
					image.Save(text, encoder, encoderParameters);
					if (new FileInfo(text).Length <= 9437184)
					{
						return text;
					}
				}
			}
			throw new RHException("La imagen es demasiado pesada para subirla (máx. ~10 MB)");
		}

		public static string NoSiteImage()
		{
			string text = Path.Combine(Refine.TmpDir, "sin_foto.png");
			using (Bitmap bitmap = new Bitmap(64, 64, PixelFormat.Format24bppRgb))
			{
				using (Graphics graphics = Graphics.FromImage(bitmap))
				{
					graphics.Clear(Color.FromArgb(128, 128, 128));
				}
				bitmap.Save(text, ImageFormat.Png);
				return text;
			}
		}

		public static string FromClipboard(string prefix)
		{
			try
			{
				if (Clipboard.ContainsFileDropList())
				{
					StringEnumerator enumerator = Clipboard.GetFileDropList().GetEnumerator();
					try
					{
						while (enumerator.MoveNext())
						{
							string current = enumerator.Current;
							if (new string[7] { ".png", ".jpg", ".jpeg", ".webp", ".bmp", ".tif", ".tiff" }.Contains(Path.GetExtension(current).ToLowerInvariant()) && File.Exists(current))
							{
								return current;
							}
						}
					}
					finally
					{
						if (enumerator is IDisposable disposable)
						{
							disposable.Dispose();
						}
					}
				}
				if (!Clipboard.ContainsImage())
				{
					return null;
				}
				using (Image image = Clipboard.GetImage())
				{
					if (image == null)
					{
						return null;
					}
					string text = Path.Combine(Refine.TmpDir, "pegadas");
					Directory.CreateDirectory(text);
					List<string> list = (from x in Directory.GetFiles(text, "*.png")
						orderby x
						select x).ToList();
					for (int num = 0; num < list.Count - 19; num++)
					{
						try
						{
							File.Delete(list[num]);
						}
						catch (Exception)
						{
						}
					}
					string text2 = Path.Combine(text, prefix + "_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".png");
					using (Bitmap bitmap = new Bitmap(image.Width, image.Height, PixelFormat.Format24bppRgb))
					{
						using (Graphics graphics = Graphics.FromImage(bitmap))
						{
							graphics.Clear(Color.Black);
							graphics.DrawImage(image, 0, 0, image.Width, image.Height);
						}
						bitmap.Save(text2, ImageFormat.Png);
					}
					return text2;
				}
			}
			catch (Exception)
			{
				return null;
			}
		}

		public static void HookWheel(Control root, MouseEventHandler h)
		{
			root.MouseWheel += h;
			root.ControlAdded += delegate(object s, ControlEventArgs e)
			{
				HookWheel(e.Control, h);
			};
			foreach (Control control in root.Controls)
			{
				HookWheel(control, h);
			}
		}
	}
}
