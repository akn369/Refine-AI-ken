using System;
using System.Collections.Generic;
using System.Linq;

namespace AIken.Refine.UI
{
	public class BtnGroup
	{
		public readonly List<FlatBtn> Items = new List<FlatBtn>();

		private bool busy;

		public string Value
		{
			get
			{
				FlatBtn flatBtn = Items.FirstOrDefault((FlatBtn o) => o.Checked);
				if (flatBtn != null)
				{
					return (string)flatBtn.Value;
				}
				return null;
			}
			set
			{
				FlatBtn flatBtn = Items.FirstOrDefault((FlatBtn o) => (string)o.Value == value);
				if (flatBtn != null)
				{
					flatBtn.Checked = true;
				}
			}
		}

		public bool Enabled
		{
			set
			{
				foreach (FlatBtn item in Items)
				{
					item.Enabled = value;
				}
			}
		}

		public event Action<string> Changed;

		public FlatBtn Add(FlatBtn b, string value)
		{
			b.Value = value;
			b.Checkable = true;
			Items.Add(b);
			b.CheckedChanged += delegate(FlatBtn x)
			{
				if (!busy)
				{
					busy = true;
					if (x.Checked)
					{
						foreach (FlatBtn item in Items)
						{
							if (item != x)
							{
								item.Checked = false;
							}
						}
					}
					if (!Items.Any((FlatBtn o) => o.Checked))
					{
						x.Checked = true;
					}
					busy = false;
					if (x.Checked && this.Changed != null)
					{
						this.Changed((string)x.Value);
					}
				}
			};
			return b;
		}
	}
}
