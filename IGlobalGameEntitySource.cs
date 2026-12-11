using System.Collections.Generic;

public interface IGlobalGameEntitySource
{
	IEnumerable<GameEntity> GlobalEntityPrefabs { get; }
}
