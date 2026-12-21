using System;
using System.Drawing;

namespace AIken.Refine.UI
{
	internal class RevitUi : IHostUi
	{
		public string UiKey => "ui_revit";

		public string CaptureFile => "revit_capture.png";

		public string ViewLabel => "Vista activa de Revit";

		public string ViewSummary => "Vista activa";

		public string CaptureTip => "Capturar la vista activa (no gasta créditos)";

		public string NoCaptureText => "Abre un proyecto de Revit para capturar la vista.";

		public bool Standalone => false;

		public CaptureOption[] Options => new CaptureOption[3]
		{
			new CaptureOption("no_shadows", "Sin sombras", "Apaga las sombras de la vista solo durante la captura"),
			new CaptureOption("annotations", "Sin anotaciones", "Oculta cotas, etiquetas, rejillas, niveles y el borde de recorte solo durante la captura"),
			new CaptureOption("realistic", "Estilo realista", "Usa el estilo visual Realista (materiales, sin aristas) solo durante la captura")
		};

		public string Note => null;

		public Color NoteDot => Theme.Muted;

		public string NoteLink => null;

		public event Action StateChanged
		{
			add
			{
			}
			remove
			{
			}
		}

		public bool OptionEnabled(string key)
		{
			return true;
		}

		public void NoteLinkClicked()
		{
		}

		public void Refresh()
		{
		}
	}
}
