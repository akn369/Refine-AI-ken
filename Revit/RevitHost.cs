using System;
using System.IO;
using AIken.Refine.UI;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace AIken.Refine.RevitAddin
{
	public class RevitHost : IHost, IExternalEventHandler
	{
		public UIApplication UiApp;

		private readonly ExternalEvent evt;

		private CaptureOptions pendingOpts;

		private string pendingPath;

		private Action<string, string> pendingDone;

		public string HostName => "Revit";

		public bool CanCapture
		{
			get
			{
				if (UiApp != null)
				{
					return UiApp.ActiveUIDocument != null;
				}
				return false;
			}
		}

		public string ProjectDir
		{
			get
			{
				try
				{
					Document document = ((UiApp.ActiveUIDocument != null) ? UiApp.ActiveUIDocument.Document : null);
					return (document != null && !string.IsNullOrEmpty(document.PathName)) ? (Path.GetDirectoryName(document.PathName) ?? "") : "";
				}
				catch (Exception)
				{
					return "";
				}
			}
		}

		public string ProjectName
		{
			get
			{
				try
				{
					Document document = ((UiApp.ActiveUIDocument != null) ? UiApp.ActiveUIDocument.Document : null);
					if (document == null)
					{
						return "";
					}
					string text = ((!string.IsNullOrEmpty(document.PathName)) ? Path.GetFileNameWithoutExtension(document.PathName) : document.Title);
					View activeView = document.ActiveView;
					return (activeView != null) ? (text + "_" + activeView.Name) : text;
				}
				catch (Exception)
				{
					return "";
				}
			}
		}

		public RevitHost(UIApplication app)
		{
			UiApp = app;
			evt = ExternalEvent.Create(this);
		}

		public void Capture(CaptureOptions o, string path, Action<string, string> done)
		{
			pendingOpts = o;
			pendingPath = path;
			pendingDone = done;
			ExternalEventRequest externalEventRequest = evt.Raise();
			if (externalEventRequest != ExternalEventRequest.Accepted && externalEventRequest != ExternalEventRequest.Pending)
			{
				done(null, "Revit no puede capturar ahora (¿hay un comando o diálogo abierto?). Inténtalo de nuevo.");
			}
		}

		public string GetName()
		{
			return "Refine AI.ken · captura";
		}

		public void Execute(UIApplication app)
		{
			Action<string, string> action = pendingDone;
			pendingDone = null;
			if (action == null)
			{
				return;
			}
			try
			{
				string arg = RevitCapture.Export(app, pendingOpts, pendingPath);
				action(arg, null);
			}
			catch (Exception ex)
			{
				action(null, ex.Message);
			}
		}
	}
}
