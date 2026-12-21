// Stubs de compilación de la API de interfaz de Revit 2025 (solo firmas).
using System;
using System.Collections.Generic;
using System.Reflection;
using Autodesk.Revit.DB;
[assembly: AssemblyVersion("25.0.0.0")]
namespace Autodesk.Revit.UI {
    public enum Result { Failed = -1, Succeeded = 0, Cancelled = 1 }
    public enum TaskDialogResult { None = 0 }
    public enum ExternalEventRequest { Accepted = 0, Pending = 1, Denied = 2, TimedOut = 3 }
    public interface IExternalApplication { Result OnStartup(UIControlledApplication application); Result OnShutdown(UIControlledApplication application); }
    public interface IExternalCommand { Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements); }
    public interface IExternalEventHandler { void Execute(UIApplication app); string GetName(); }
    public class RibbonItemData { }
    public class ButtonData : RibbonItemData { }
    public class PushButtonData : ButtonData { public PushButtonData(string name, string text, string assemblyName, string className) { } }
    public class RibbonItem { public string ToolTip { get { return null; } set { } } }
    public class RibbonButton : RibbonItem { }
    public class PushButton : RibbonButton { }
    public class RibbonPanel { public RibbonItem AddItem(RibbonItemData itemData) { return null; } }
    public class UIControlledApplication {
        public void CreateRibbonTab(string tabName) { }
        public RibbonPanel CreateRibbonPanel(string tabName, string panelName) { return null; }
    }
    public class TaskDialog { public static TaskDialogResult Show(string title, string mainInstruction) { return 0; } }
    public class UIView : IDisposable { public ElementId ViewId { get { return null; } } public Rectangle GetWindowRectangle() { return null; } public void Dispose() { } }
    public class UIDocument : IDisposable { public Document Document { get { return null; } } public IList<UIView> GetOpenUIViews() { return null; } public void Dispose() { } }
    public class UIApplication : IDisposable { public IntPtr MainWindowHandle { get { return IntPtr.Zero; } } public UIDocument ActiveUIDocument { get { return null; } } public void Dispose() { } }
    public class ExternalCommandData { public UIApplication Application { get { return null; } } }
    public class ExternalEvent : IDisposable { public static ExternalEvent Create(IExternalEventHandler handler) { return null; } public ExternalEventRequest Raise() { return 0; } public void Dispose() { } }
}
