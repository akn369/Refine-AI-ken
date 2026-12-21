namespace AIken.Refine
{
	public sealed class Moment
	{
		public int From;

		public int To;

		public string Icon;

		public string Name;

		public string Prompt;

		public Moment(int f, int t, string icon, string name, string prompt)
		{
			From = f;
			To = t;
			Icon = icon;
			Name = name;
			Prompt = prompt;
		}
	}
}
