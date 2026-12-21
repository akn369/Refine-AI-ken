using System;

namespace AIken.Refine
{
	public class RHException : Exception
	{
		public int? Code { get; private set; }

		public RHException(string msg, int? code = null)
			: base(msg)
		{
			Code = code;
		}
	}
}
