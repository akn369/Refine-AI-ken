using System.Collections.Generic;

namespace AIken.Refine.UI
{
	public class CaptureOptions
	{
		public bool NoShadows = true;

		public bool HideAnnotations = true;

		public bool Realistic = true;

		public int LongSide = 2048;

		public Dictionary<string, bool> Flags = new Dictionary<string, bool>();

		public bool Flag(string key)
		{
			bool value;
			return Flags.TryGetValue(key, out value) && value;
		}
	}
}
