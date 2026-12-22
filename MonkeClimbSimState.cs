public struct MonkeClimbSimState
{
	public const int MaxPlayers = 4;

	public const int BitsPerRow = 4;

	public const int WindowRows = 16;

	public bool GameActive;

	public int Countdown;

	public uint Seed;

	public int CameraY;

	public int FirstRow;

	public ulong UsedBranches;

	public int HighScore;

	public bool Multiplayer;

	public int NextSpawnRow;

	public int WinnerNumber;

	public MonkeClimber P0;

	public MonkeClimber P1;

	public MonkeClimber P2;

	public MonkeClimber P3;

	private const int HeaderInts = 10;

	private const int PlayerInts = 10;

	private static readonly int[] packed = new int[50];

	private static readonly object[] serializedSpace = new object[1];

	public static ref MonkeClimber Player(ref MonkeClimbSimState state, int idx)
	{
		switch (idx)
		{
		case 0:
			return ref state.P0;
		case 1:
			return ref state.P1;
		case 2:
			return ref state.P2;
		default:
			return ref state.P3;
		}
	}

	public static MonkeClimber GetPlayer(in MonkeClimbSimState state, int idx)
	{
		return idx switch
		{
			0 => state.P0, 
			1 => state.P1, 
			2 => state.P2, 
			_ => state.P3, 
		};
	}

	public object[] Serialize()
	{
		packed[0] = (GameActive ? 1 : 0) | (Multiplayer ? 2 : 0);
		packed[1] = Countdown;
		packed[2] = (int)Seed;
		packed[3] = CameraY;
		packed[4] = FirstRow;
		packed[5] = (int)UsedBranches;
		packed[6] = (int)(UsedBranches >> 32);
		packed[7] = HighScore;
		packed[8] = NextSpawnRow;
		packed[9] = WinnerNumber;
		for (int i = 0; i < 4; i++)
		{
			MonkeClimber player = GetPlayer(this, i);
			int num = 10 + i * 10;
			packed[num] = player.X;
			packed[num + 1] = player.Y;
			packed[num + 2] = player.VelX;
			packed[num + 3] = player.VelY;
			packed[num + 4] = player.BranchRow;
			packed[num + 5] = player.BranchCol;
			packed[num + 6] = player.Status | (player.Facing + 1 << 8) | (player.JumpBufferDir + 1 << 16) | (player.JumpBufferFrames << 24);
			packed[num + 7] = player.SpawnRow;
			packed[num + 8] = player.ScoreRow;
			packed[num + 9] = player.Score;
		}
		serializedSpace[0] = packed;
		return serializedSpace;
	}

	public bool Deserialize(object[] data)
	{
		if (data == null || data.Length != 1 || !(data[0] is int[] array) || array.Length != packed.Length)
		{
			return false;
		}
		MonkeClimbSimState state = new MonkeClimbSimState
		{
			GameActive = ((array[0] & 1) != 0),
			Multiplayer = ((array[0] & 2) != 0),
			Countdown = array[1],
			Seed = (uint)array[2],
			CameraY = array[3],
			FirstRow = array[4],
			UsedBranches = ((uint)array[5] | ((ulong)(uint)array[6] << 32)),
			HighScore = array[7],
			NextSpawnRow = array[8],
			WinnerNumber = array[9]
		};
		if (state.Countdown < 0 || state.CameraY < 0 || state.FirstRow < 0 || state.HighScore < 0 || state.NextSpawnRow < 0 || state.WinnerNumber < 0 || state.WinnerNumber > 4)
		{
			return false;
		}
		for (int i = 0; i < 4; i++)
		{
			int num = 10 + i * 10;
			int num2 = array[num + 6];
			ref MonkeClimber reference = ref Player(ref state, i);
			reference.X = array[num];
			reference.Y = array[num + 1];
			reference.VelX = array[num + 2];
			reference.VelY = array[num + 3];
			reference.BranchRow = array[num + 4];
			reference.BranchCol = array[num + 5];
			reference.Status = (byte)(num2 & 0xFF);
			reference.Facing = (sbyte)(((num2 >> 8) & 0xFF) - 1);
			reference.JumpBufferDir = (sbyte)(((num2 >> 16) & 0xFF) - 1);
			reference.JumpBufferFrames = (byte)((num2 >> 24) & 0xFF);
			reference.SpawnRow = array[num + 7];
			reference.ScoreRow = array[num + 8];
			reference.Score = array[num + 9];
			if (reference.Status > 2 || reference.SpawnRow < 0 || reference.ScoreRow < 0 || reference.Score < 0 || reference.BranchRow < -1 || reference.BranchCol < 0 || reference.BranchCol >= 4 || reference.Facing < -1 || reference.Facing > 1 || reference.JumpBufferDir < -1 || reference.JumpBufferDir > 1)
			{
				return false;
			}
		}
		this = state;
		return true;
	}
}
