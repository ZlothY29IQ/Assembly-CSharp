using System.Collections.Generic;

namespace GorillaTagScripts.Builder;

public static class SharedBlocksBrowseSorts
{
	public const SharedBlocksBrowseSort DEFAULT_SORT = SharedBlocksBrowseSort.TopAllTimeDecay;

	public static List<SharedBlocksBrowseSortConfig> CreateDefaults()
	{
		return new List<SharedBlocksBrowseSortConfig>
		{
			new SharedBlocksBrowseSortConfig
			{
				sort = SharedBlocksBrowseSort.TopAllTimeDecay,
				label = "TOP ALL TIME",
				serverSort = "Top"
			},
			new SharedBlocksBrowseSortConfig
			{
				sort = SharedBlocksBrowseSort.NewlyCreatedVotes,
				label = "NEW + VOTES",
				serverSort = "NewlyCreated"
			},
			new SharedBlocksBrowseSortConfig
			{
				sort = SharedBlocksBrowseSort.RecentlyUpdatedVotes,
				label = "UPDATED + VOTES",
				serverSort = "RecentlyUpdated"
			},
			new SharedBlocksBrowseSortConfig
			{
				sort = SharedBlocksBrowseSort.NewlyCreated,
				label = "NEWLY CREATED",
				serverSort = "NewlyCreatedRaw"
			},
			new SharedBlocksBrowseSortConfig
			{
				sort = SharedBlocksBrowseSort.RecentlyUpdated,
				label = "RECENTLY UPDATED",
				serverSort = "RecentlyUpdatedRaw"
			}
		};
	}
}
