using System;

namespace AIken.Refine.UI
{
	public interface IHost
	{
		string HostName { get; }

		bool CanCapture { get; }

		string ProjectDir { get; }

		string ProjectName { get; }

		void Capture(CaptureOptions o, string path, Action<string, string> done);
	}
}
