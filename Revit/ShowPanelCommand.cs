using System;
using System.Windows.Forms;
using AIken.Refine.UI;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace AIken.Refine.RevitAddin
{
	[Transaction(TransactionMode.Manual)]
	public class ShowPanelCommand : IExternalCommand
	{
		private static PanelForm panel;

		private static RevitHost host;

		public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
		{
			try
			{
				if (host == null)
				{
					host = new RevitHost(commandData.Application);
				}
				host.UiApp = commandData.Application;
				if (panel != null && !panel.IsDisposed)
				{
					if (panel.WindowState == FormWindowState.Minimized)
					{
						panel.WindowState = FormWindowState.Normal;
					}
					panel.Activate();
					return Result.Succeeded;
				}
				panel = new PanelForm(host);
				WindowWrapper owner = new WindowWrapper(commandData.Application.MainWindowHandle);
				panel.Show(owner);
				return Result.Succeeded;
			}
			catch (Exception ex)
			{
				message = ex.Message;
				return Result.Failed;
			}
		}
	}
}
