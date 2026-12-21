using System;
using System.Drawing;

namespace AIken.Refine.UI
{
	public interface IHostUi
	{
		string UiKey { get; }

		string CaptureFile { get; }

		string ViewLabel { get; }

		string ViewSummary { get; }

		string CaptureTip { get; }

		string NoCaptureText { get; }

		bool Standalone { get; }

		CaptureOption[] Options { get; }

		string Note { get; }

		Color NoteDot { get; }

		string NoteLink { get; }

		event Action StateChanged;

		bool OptionEnabled(string key);

		void NoteLinkClicked();

		void Refresh();
	}
}
