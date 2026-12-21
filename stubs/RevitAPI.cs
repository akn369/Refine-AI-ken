// Stubs de compilación de la API de Revit 2025 (solo firmas; Revit carga sus propias DLL).
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
[assembly: AssemblyVersion("25.0.0.0")]
namespace Autodesk.Revit.Exceptions {
    public class ApplicationException : System.ApplicationException { }
    public class ArgumentException : ApplicationException { }
}
namespace Autodesk.Revit.Attributes {
    public enum TransactionMode { Automatic = 0, Manual = 1, ReadOnly = 2 }
    [AttributeUsage(AttributeTargets.Class)] public class TransactionAttribute : Attribute { public TransactionAttribute(TransactionMode mode) { } }
}
namespace Autodesk.Revit.DB {
    public class APIObject : IDisposable { public bool IsReadOnly { get { return false; } } public void Dispose() { } }
    public class ElementId : APIObject { }
    public class ElementSet : APIObject { }
    public class Rectangle : APIObject { public int Left { get { return 0; } } public int Top { get { return 0; } } public int Right { get { return 0; } } public int Bottom { get { return 0; } } }
    public class Parameter : APIObject { public int AsInteger() { return 0; } public bool Set(int value) { return true; } }
    public enum BuiltInParameter { INVALID = -1 }
    public class Element : IDisposable {
        public ElementId Id { get { return null; } }
        public string Name { get { return null; } set { } }
        [IndexerName("Parameter")] public Parameter this[BuiltInParameter p] { get { return null; } }
        public void Dispose() { }
    }
    public enum ViewType { Undefined = 0 }
    public enum DisplayStyle { Undefined = -1 }
    public class View : Element {
        public ViewType ViewType { get { return 0; } }
        public bool IsTemplate { get { return false; } }
        public DisplayStyle DisplayStyle { get { return 0; } set { } }
        public bool AreAnnotationCategoriesHidden { get { return false; } set { } }
        public bool CropBoxVisible { get { return false; } set { } }
    }
    public enum ExportRange { VisibleRegionOfCurrentView = 0 }
    public enum FitDirectionType { Horizontal = 0, Vertical = 1 }
    public enum ImageFileType { BMP = 0 }
    public enum ImageResolution { DPI_72 = 0 }
    public enum ZoomFitType { FitToPage = 0 }
    public class ImageExportOptions : IDisposable {
        public ExportRange ExportRange { get; set; }
        public string FilePath { get; set; }
        public FitDirectionType FitDirection { get; set; }
        public ImageFileType HLRandWFViewsFileType { get; set; }
        public ImageFileType ShadowViewsFileType { get; set; }
        public ImageResolution ImageResolution { get; set; }
        public ZoomFitType ZoomType { get; set; }
        public int PixelSize { get; set; }
        public void Dispose() { }
    }
    public class Document : IDisposable {
        public View ActiveView { get { return null; } }
        public bool IsReadOnly { get { return false; } }
        public string PathName { get { return null; } }
        public string Title { get { return null; } }
        public void ExportImage(ImageExportOptions options) { }
        public void Dispose() { }
    }
    public enum TransactionStatus { Uninitialized = 0 }
    public class Transaction : IDisposable {
        public Transaction(Document document, string name) { }
        public TransactionStatus Start() { return 0; }
        public TransactionStatus Commit() { return 0; }
        public void Dispose() { }
    }
    public class TransactionGroup : IDisposable {
        public TransactionGroup(Document document, string name) { }
        public TransactionStatus Start() { return 0; }
        public TransactionStatus RollBack() { return 0; }
        public bool HasStarted() { return false; }
        public bool HasEnded() { return false; }
        public void Dispose() { }
    }
}
