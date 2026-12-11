public interface ITieredCosmeticKind
{
	bool IsDirty { get; set; }

	void ConnectEvents();

	void DisconnectEvents();

	int FetchValue();
}
