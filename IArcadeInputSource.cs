public interface IArcadeInputSource
{
	bool IsHeld { get; }

	ArcadeButtons ReadButtons();

	void ForceRelease();
}
