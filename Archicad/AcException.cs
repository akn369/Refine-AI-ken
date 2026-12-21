using System;

namespace AIken.Refine.ArchicadApp
{
	public class AcException : Exception
	{
		public readonly bool Connection;

		public readonly int Code;

		public AcException(string msg, bool connection = false, int code = 0)
			: base(msg)
		{
			Connection = connection;
			Code = code;
		}
	}
}
