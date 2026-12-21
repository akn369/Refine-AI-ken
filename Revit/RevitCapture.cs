using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AIken.Refine.UI;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace AIken.Refine.RevitAddin
{
	public static class RevitCapture
	{
		public static string Export(UIApplication app, CaptureOptions o, string path)
		{
			UIDocument activeUIDocument = app.ActiveUIDocument;
			if (activeUIDocument == null)
			{
				throw new RHException("Abre un proyecto de Revit para capturar la vista.");
			}
			Document document = activeUIDocument.Document;
			View view = document.ActiveView;
			if (view == null)
			{
				throw new RHException("No hay una vista activa.");
			}
			if (view.ViewType == (ViewType)5 || view.ViewType == (ViewType)7 || view.ViewType == (ViewType)12)
			{
				throw new RHException("Esta vista no se puede capturar. Usa una vista 3D, cámara, alzado o plano.");
			}
			int num = 16;
			int num2 = 9;
			try
			{
				foreach (UIView openUIView in activeUIDocument.GetOpenUIViews())
				{
					if (openUIView.ViewId.Equals(view.Id))
					{
						Rectangle windowRectangle = openUIView.GetWindowRectangle();
						num = Math.Max(1, windowRectangle.Right - windowRectangle.Left);
						num2 = Math.Max(1, windowRectangle.Bottom - windowRectangle.Top);
					}
				}
			}
			catch (Exception)
			{
			}
			string text = Path.GetDirectoryName(path) ?? Refine.TmpDir;
			Directory.CreateDirectory(text);
			string text2 = "refine_export_" + DateTime.Now.ToString("HHmmssfff");
			ImageExportOptions options = new ImageExportOptions
			{
				ExportRange = (ExportRange)1,
				FilePath = Path.Combine(text, text2),
				FitDirection = ((num < num2) ? FitDirectionType.Vertical : FitDirectionType.Horizontal),
				HLRandWFViewsFileType = (ImageFileType)4,
				ShadowViewsFileType = (ImageFileType)4,
				ImageResolution = (ImageResolution)1,
				ZoomType = ZoomFitType.FitToPage,
				PixelSize = Math.Max(512, Math.Min(8000, o.LongSide))
			};
			bool flag = (o.NoShadows || o.HideAnnotations || o.Realistic) && !document.IsReadOnly && !view.IsTemplate;
			TransactionGroup transactionGroup = null;
			List<string> skipped = new List<string>();
			DateTime start = DateTime.Now.AddSeconds(-2.0);
			try
			{
				if (flag)
				{
					transactionGroup = new TransactionGroup(document, "Refine AI.ken · captura");
					transactionGroup.Start();
					using (Transaction transaction = new Transaction(document, "Refine AI.ken · vista"))
					{
						transaction.Start();
						if (o.Realistic)
						{
							Try(delegate
							{
								if (view.DisplayStyle != (DisplayStyle)6)
								{
									view.DisplayStyle = (DisplayStyle)6;
								}
							}, "estilo realista", skipped);
						}
						if (o.NoShadows)
						{
							Try(delegate
							{
								//IL_0011: Expected I4, but got I8
								Parameter parameter = view[(BuiltInParameter)(-1005132)];
								if (parameter != null && !parameter.IsReadOnly && parameter.AsInteger() != 0)
								{
									parameter.Set(0);
								}
							}, "sombras", skipped);
						}
						if (o.HideAnnotations)
						{
							Try(delegate
							{
								if (!view.AreAnnotationCategoriesHidden)
								{
									view.AreAnnotationCategoriesHidden = true;
								}
							}, "anotaciones", skipped);
							Try(delegate
							{
								if (view.CropBoxVisible)
								{
									view.CropBoxVisible = false;
								}
							}, "borde de recorte", skipped);
						}
						transaction.Commit();
					}
				}
				document.ExportImage(options);
			}
			finally
			{
				if (transactionGroup != null && transactionGroup.HasStarted() && !transactionGroup.HasEnded())
				{
					transactionGroup.RollBack();
				}
			}
			FileInfo obj = (from f in new DirectoryInfo(text).GetFiles(text2 + "*.png")
				where f.LastWriteTime >= start
				orderby f.LastWriteTime descending
				select f).FirstOrDefault() ?? throw new RHException("Revit no exportó la imagen de la vista.");
			if (File.Exists(path))
			{
				File.Delete(path);
			}
			File.Move(obj.FullName, path);
			return path;
		}

		private static void Try(Action a, string what, List<string> skipped)
		{
			try
			{
				a();
			}
			catch (Exception)
			{
				skipped.Add(what);
			}
		}
	}
}
