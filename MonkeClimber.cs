public struct MonkeClimber
{
	public const byte NotPlaying = 0;

	public const byte Climbing = 1;

	public const byte Fallen = 2;

	public int X;

	public int Y;

	public int VelX;

	public int VelY;

	public int BranchRow;

	public int BranchCol;

	public byte Status;

	public sbyte Facing;

	public sbyte JumpBufferDir;

	public byte JumpBufferFrames;

	public int SpawnRow;

	public int ScoreRow;

	public int Score;

	public bool OnBranch => BranchRow >= 0;
}
