using System;
using System.Windows.Forms;

namespace AIken.Refine.RevitAddin
{
	internal class WindowWrapper : IWin32Window
	{
		public IntPtr Handle { get; private set; }

		public WindowWrapper(IntPtr h)
		{
			Handle = h;
		}
	}
}
