public interface IEvolvingCosmetic
{
	int SelectedObjectIndex { get; }

	string PlayfabId { get; }

	void GoBack();

	void GoForward();

	bool CanGoBack();

	bool CanGoForward();

	void MatchStage(IEvolvingCosmetic other);
}
