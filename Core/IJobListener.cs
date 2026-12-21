namespace AIken.Refine
{
	public interface IJobListener
	{
		void OnProgress(string text);

		void OnPhase(string state, int queueSecs, int runSecs);
	}
}
