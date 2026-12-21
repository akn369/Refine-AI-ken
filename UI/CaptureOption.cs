namespace AIken.Refine.UI
{
	public class CaptureOption
	{
		public string Key;

		public string Label;

		public string Tip;

		public bool Default = true;

		public CaptureOption(string key, string label, string tip, bool def = true)
		{
			Key = key;
			Label = label;
			Tip = tip;
			Default = def;
		}
	}
}
