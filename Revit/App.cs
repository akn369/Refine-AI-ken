using System;
using System.IO;
using System.Reflection;
using Autodesk.Revit.Exceptions;
using Autodesk.Revit.UI;

namespace AIken.Refine.RevitAddin
{
	public class App : IExternalApplication
	{
		public const string TabName = "Refine AI.ken";

		public Result OnStartup(UIControlledApplication app)
		{
			try
			{
				try
				{
					app.CreateRibbonTab("Refine AI.ken");
				}
				catch (Autodesk.Revit.Exceptions.ArgumentException)
				{
				}
				RibbonPanel ribbonPanel = app.CreateRibbonPanel("Refine AI.ken", "Render con IA");
				string location = Assembly.GetExecutingAssembly().Location;
				PushButtonData itemData = new PushButtonData("RefineAIken", "Refine\nAI.ken", location, typeof(ShowPanelCommand).FullName);
				if (ribbonPanel.AddItem(itemData) is PushButton pushButton)
				{
					pushButton.ToolTip = "Convierte la vista activa en un render con IA (RunningHub): contexto, hora del día y foto del lugar.";
					string path = Path.GetDirectoryName(location) ?? "";
					SetImage(pushButton, "LargeImage", Path.Combine(path, "icons", "refine_32.png"));
					SetImage(pushButton, "Image", Path.Combine(path, "icons", "refine_16.png"));
				}
			}
			catch (Exception ex2)
			{
				TaskDialog.Show("Refine AI.ken", "No se pudo crear la pestaña de Refine AI.ken:\n" + ex2.Message);
			}
			return Result.Succeeded;
		}

		public Result OnShutdown(UIControlledApplication app)
		{
			return Result.Succeeded;
		}

		private static void SetImage(object button, string prop, string file)
		{
			try
			{
				if (!File.Exists(file))
				{
					return;
				}
				Type type = Type.GetType("System.Windows.Media.Imaging.BitmapImage, PresentationCore");
				if (!(type == null))
				{
					object obj = Activator.CreateInstance(type);
					type.GetMethod("BeginInit").Invoke(obj, null);
					type.GetProperty("UriSource").SetValue(obj, new Uri(file), null);
					PropertyInfo property = type.GetProperty("CacheOption");
					if (property != null)
					{
						property.SetValue(obj, Enum.Parse(property.PropertyType, "OnLoad"), null);
					}
					type.GetMethod("EndInit").Invoke(obj, null);
					PropertyInfo property2 = button.GetType().GetProperty(prop);
					if (property2 != null)
					{
						property2.SetValue(button, obj, null);
					}
				}
			}
			catch (Exception)
			{
			}
		}
	}
}
