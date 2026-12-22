using System.Collections.Generic;
using GorillaTagScripts.Builder;
using UnityEngine;

[CreateAssetMenu(fileName = "BuilderTableSerializationConfig", menuName = "GorillaTag/Builder/Serialization", order = 0)]
public class BuilderTableSerializationConfig : ScriptableObject
{
	public string tableConfigurationKey;

	public string titleDataKey;

	public string startingMapConfigKey;

	public List<string> scanSlotMothershipKeys;

	public string scanSlotDevKey;

	public string publishedScanMothershipKey;

	public string timeAppend;

	public string playfabScanKey;

	public string recentVotesPrefsKey;

	public string localMapsPrefsKey;

	public List<SharedBlocksBrowseSortConfig> browseSorts = SharedBlocksBrowseSorts.CreateDefaults();

	public int browseFetchSize = 100;

	public int browseRandomPoolSize = 25;
}
