using Photon.Pun;
using UnityEngine;

public class MonkeClimbSimulator : MonoBehaviour, IArcadeSimulator<MonkeClimbSimState>, IArcadeSimulator
{
	[Header("Screen")]
	[SerializeField]
	private Vector2Int screenHalfSize = new Vector2Int(9000, 6000);

	[SerializeField]
	private int climberHalfWidth = 400;

	[SerializeField]
	private int climberHeight = 1600;

	[SerializeField]
	private int unitsPerScore = 1000;

	[Header("Movement")]
	[SerializeField]
	private int jumpSpeed = 620;

	[SerializeField]
	private int gravity = 15;

	[SerializeField]
	private int maxFallSpeed = 700;

	[SerializeField]
	private int maxAirSpeed = 620;

	[SerializeField]
	private int airAccel = 80;

	[SerializeField]
	private int airDrag = 30;

	[SerializeField]
	private int grabReach = 300;

	[SerializeField]
	private int jumpBufferFrames = 4;

	[Header("Branches")]
	[SerializeField]
	private int startRowY = 1500;

	[SerializeField]
	private int rowSpacing = 1500;

	[SerializeField]
	private int rowJitter = 300;

	[SerializeField]
	private int minBranchesPerRow = 1;

	[SerializeField]
	private int maxBranchesPerRow = 2;

	[SerializeField]
	private int easyUntilScore = 10;

	[SerializeField]
	private int easyMinBranchesPerRow = 2;

	[SerializeField]
	private int easyMaxBranchesPerRow = 3;

	[SerializeField]
	private int hardFromScore = 50;

	[SerializeField]
	private int hardMinBranchesPerRow = 1;

	[SerializeField]
	private int hardMaxBranchesPerRow = 1;

	[SerializeField]
	private int extremeFromScore = 100;

	[SerializeField]
	private int extremeBlockRows = 2;

	[SerializeField]
	private int branchHalfWidthMin = 900;

	[SerializeField]
	private int branchHalfWidthMax = 1600;

	[SerializeField]
	private int startBranchHalfWidth = 1000;

	[Header("Scrolling")]
	[SerializeField]
	private int countdownFrames = 90;

	[SerializeField]
	private int minScrollSpeed = 15;

	[SerializeField]
	private int maxScrollSpeed = 45;

	[SerializeField]
	private int scrollRampDivisor = 3000;

	[SerializeField]
	private int catchUpSpeed = 100;

	[Header("Multiplayer")]
	[SerializeField]
	private int respawnIntervalScore = 30;

	[SerializeField]
	private int winScore = 10;

	[SerializeField]
	private int respawnScrollSpeed = 400;

	private RollbackGameEngine<MonkeClimbSimState> rollbackEngine;

	[SerializeField]
	private ArcadeMachineJoystickNetworkState[] sticks;

	private MonkeClimbView view;

	public int currentFrame => rollbackEngine.currentFrame;

	public ArcadeMachineJoystickNetworkState[] InputChannels => sticks;

	internal Vector2Int ScreenHalfSize => screenHalfSize;

	internal int UnitsPerScore => unitsPerScore;

	internal float FrameDuration
	{
		get
		{
			if (rollbackEngine == null)
			{
				return 1f / 30f;
			}
			return rollbackEngine.frameDuration;
		}
	}

	private void Start()
	{
		rollbackEngine = new RollbackGameEngine<MonkeClimbSimState>(this, sticks);
		minBranchesPerRow = Mathf.Clamp(minBranchesPerRow, 0, 4);
		maxBranchesPerRow = Mathf.Clamp(maxBranchesPerRow, minBranchesPerRow, 4);
		easyMinBranchesPerRow = Mathf.Clamp(easyMinBranchesPerRow, 0, 4);
		easyMaxBranchesPerRow = Mathf.Clamp(easyMaxBranchesPerRow, easyMinBranchesPerRow, 4);
		hardMinBranchesPerRow = Mathf.Clamp(hardMinBranchesPerRow, 0, 4);
		hardMaxBranchesPerRow = Mathf.Clamp(hardMaxBranchesPerRow, hardMinBranchesPerRow, 4);
		extremeBlockRows = Mathf.Max(1, extremeBlockRows);
		branchHalfWidthMax = Mathf.Max(branchHalfWidthMin, branchHalfWidthMax);
		rowSpacing = Mathf.Max(1, rowSpacing);
		rowJitter = Mathf.Clamp(rowJitter, 0, rowSpacing / 2);
		scrollRampDivisor = Mathf.Max(1, scrollRampDivisor);
		unitsPerScore = Mathf.Max(1, unitsPerScore);
		respawnIntervalScore = Mathf.Max(respawnIntervalScore, rowSpacing / unitsPerScore + 1);
		winScore = Mathf.Max(1, winScore);
		if (13 * rowSpacing - 2 * rowJitter < 2 * screenHalfSize.y)
		{
			Debug.LogError($"MonkeClimb: rowSpacing {rowSpacing} is too small to fill a screen of height {2 * screenHalfSize.y}");
		}
		if (rowSpacing + 2 * rowJitter >= jumpSpeed * jumpSpeed / (2 * gravity))
		{
			Debug.LogWarning($"MonkeClimb: jump height {jumpSpeed * jumpSpeed / (2 * gravity)} can't always reach the next row (up to {rowSpacing + 2 * rowJitter} apart)");
		}
		StartGame();
	}

	private void Update()
	{
		if (!PhotonNetwork.InRoom)
		{
			if (view != null)
			{
				view.ShowTitleOnly();
			}
		}
		else
		{
			rollbackEngine.Update();
		}
	}

	public void SetView(MonkeClimbView newView)
	{
		view = newView;
		if (!(view == null))
		{
			if (rollbackEngine != null && PhotonNetwork.InRoom)
			{
				view.Display(rollbackEngine.CurrentState);
			}
			else
			{
				view.ShowTitleOnly();
			}
		}
	}

	public void ClearView(MonkeClimbView oldView)
	{
		if (view == oldView)
		{
			view = null;
		}
	}

	public void Display(MonkeClimbSimState gameState)
	{
		if (view != null)
		{
			view.Display(in gameState);
		}
	}

	private void PlaySound(MonkeClimbSound sound, bool withAudio)
	{
		if (withAudio && view != null)
		{
			view.PlaySound(sound);
		}
	}

	public void StartGame()
	{
		rollbackEngine.StartGame(new MonkeClimbSimState
		{
			GameActive = false
		});
	}

	public void JoinGameInProgress(double anchorFrameTimestamp, int anchorFrame, object[] anchorFrameData)
	{
		MonkeClimbSimState anchorState = default;
		if (anchorState.Deserialize(anchorFrameData))
		{
			rollbackEngine.JoinGameInProgress(anchorFrameTimestamp, anchorFrame, anchorState);
		}
	}

	public void FinalizeJoinGameData(out double anchorFrameTimestamp, out int anchorFrame, out object[] anchorFrameData)
	{
		rollbackEngine.FinalizeJoinGameData(out anchorFrameTimestamp, out anchorFrame, out var anchorState);
		anchorFrameData = anchorState.Serialize();
	}

	public void Tick(ref MonkeClimbSimState s, ArcadeButtons[] playerInputs, ArcadeButtons[] playerInputsLastFrame, int frame, bool withAudio = false)
	{
		int num = Mathf.Min(playerInputs.Length, 4);
		if (!s.GameActive)
		{
			bool flag = false;
			for (int i = 0; i < num; i++)
			{
				if (playerInputs[i].HasFlag(ArcadeButtons.GRAB) && !playerInputsLastFrame[i].HasFlag(ArcadeButtons.GRAB))
				{
					flag = true;
				}
			}
			if (!flag)
			{
				return;
			}
			StartMatch(ref s, frame);
			PlaySound(MonkeClimbSound.Start, withAudio);
		}
		if (s.Countdown > 0)
		{
			for (int j = 0; j < num; j++)
			{
				if (playerInputs[j].HasFlag(ArcadeButtons.GRAB) && MonkeClimbSimState.GetPlayer(in s, j).Status == 0)
				{
					JoinMatch(ref s, j);
				}
			}
			s.Countdown--;
			if (s.Countdown != 0)
			{
				return;
			}
			int num2 = 0;
			for (int k = 0; k < 4; k++)
			{
				if (MonkeClimbSimState.GetPlayer(in s, k).Status != 0)
				{
					num2++;
				}
			}
			s.Multiplayer = num2 >= 2;
			s.NextSpawnRow = NextSpawnRowAfter(0);
			return;
		}
		for (int l = 0; l < num; l++)
		{
			MonkeClimber c = MonkeClimbSimState.GetPlayer(in s, l);
			if (c.Status == 1 && !IsWaitingToStart(in s, in c))
			{
				UpdateClimber(ref s, l, playerInputs[l], playerInputsLastFrame[l], withAudio);
			}
		}
		HandleCollisions(ref s, num, playerInputs, withAudio);
		Scroll(ref s);
		for (int m = 0; m < 4; m++)
		{
			ref MonkeClimber reference = ref MonkeClimbSimState.Player(ref s, m);
			if (reference.Status == 1 && reference.Y + climberHeight < s.CameraY)
			{
				reference.Status = 2;
				PlaySound(MonkeClimbSound.Fall, withAudio);
			}
		}
		if (s.Multiplayer)
		{
			if (UpdateScores(ref s, withAudio))
			{
				return;
			}
			SpawnPlayers(ref s, num, playerInputs, withAudio);
		}
		bool flag2 = false;
		bool flag3 = false;
		for (int n = 0; n < 4; n++)
		{
			if (MonkeClimbSimState.GetPlayer(in s, n).Status == 1)
			{
				flag2 = true;
			}
			if (n < num && playerInputs[n].HasFlag(ArcadeButtons.GRAB))
			{
				flag3 = true;
			}
		}
		if (!flag2 && (!s.Multiplayer || !flag3))
		{
			s.GameActive = false;
			if (!s.Multiplayer)
			{
				s.HighScore = Mathf.Max(s.HighScore, s.CameraY);
			}
			PlaySound(MonkeClimbSound.GameOver, withAudio);
		}
	}

	private void StartMatch(ref MonkeClimbSimState s, int frame)
	{
		int highScore = s.HighScore;
		s = new MonkeClimbSimState
		{
			GameActive = true,
			Countdown = Mathf.Max(1, countdownFrames),
			Seed = Hash(1299148395u, frame, 0),
			HighScore = highScore
		};
	}

	private void JoinMatch(ref MonkeClimbSimState s, int p)
	{
		PlaceOnStartRow(ref s, p, 0);
	}

	private void PlaceOnStartRow(ref MonkeClimbSimState s, int p, int row)
	{
		BranchShape(in s, row, p, 4, out var x, out var _);
		ref MonkeClimber reference = ref MonkeClimbSimState.Player(ref s, p);
		int score = ((reference.Status != 0) ? reference.Score : 0);
		reference = new MonkeClimber
		{
			Status = 1,
			X = x,
			Y = RowY(in s, row),
			BranchRow = row,
			BranchCol = p,
			Facing = (sbyte)((x < 0) ? 1 : (-1)),
			SpawnRow = row,
			ScoreRow = NextSpawnRowAfter(row),
			Score = score
		};
	}

	private bool UpdateScores(ref MonkeClimbSimState s, bool withAudio)
	{
		for (int i = 0; i < 4; i++)
		{
			ref MonkeClimber reference = ref MonkeClimbSimState.Player(ref s, i);
			if (reference.Status == 1 && !IsWaitingToStart(in s, in reference) && reference.Y > RowY(in s, reference.ScoreRow))
			{
				reference.Score++;
				reference.ScoreRow = NextSpawnRowAfter(reference.ScoreRow);
				if (reference.Score >= winScore)
				{
					s.GameActive = false;
					s.WinnerNumber = i + 1;
					PlaySound(MonkeClimbSound.Win, withAudio);
					return true;
				}
				PlaySound(MonkeClimbSound.Score, withAudio);
			}
		}
		return false;
	}

	private void SpawnPlayers(ref MonkeClimbSimState s, int numPlayers, ArcadeButtons[] playerInputs, bool withAudio)
	{
		while (RowY(in s, s.NextSpawnRow) < s.CameraY)
		{
			s.NextSpawnRow = NextSpawnRowAfter(s.NextSpawnRow);
		}
		int nextSpawnRow = s.NextSpawnRow;
		if (RowY(in s, nextSpawnRow) + climberHeight > s.CameraY + 2 * screenHalfSize.y)
		{
			return;
		}
		s.NextSpawnRow = NextSpawnRowAfter(nextSpawnRow);
		bool flag = false;
		for (int i = 0; i < numPlayers; i++)
		{
			if (MonkeClimbSimState.GetPlayer(in s, i).Status != 1 && playerInputs[i].HasFlag(ArcadeButtons.GRAB))
			{
				PlaceOnStartRow(ref s, i, nextSpawnRow);
				flag = true;
			}
		}
		if (flag)
		{
			PlaySound(MonkeClimbSound.Respawn, withAudio);
		}
	}

	private bool IsWaitingToStart(in MonkeClimbSimState s, in MonkeClimber c)
	{
		if (c.SpawnRow > 0 && c.BranchRow == c.SpawnRow)
		{
			return RowY(in s, c.SpawnRow) > s.CameraY + screenHalfSize.y;
		}
		return false;
	}

	private void UpdateClimber(ref MonkeClimbSimState s, int p, ArcadeButtons buttons, ArcadeButtons lastButtons, bool withAudio)
	{
		ref MonkeClimber reference = ref MonkeClimbSimState.Player(ref s, p);
		int num = InputDir(buttons);
		bool flag = buttons.HasFlag(ArcadeButtons.LEFT) && !lastButtons.HasFlag(ArcadeButtons.LEFT);
		bool flag2 = buttons.HasFlag(ArcadeButtons.RIGHT) && !lastButtons.HasFlag(ArcadeButtons.RIGHT);
		if (flag != flag2)
		{
			reference.JumpBufferDir = (sbyte)((!flag) ? 1 : (-1));
			reference.JumpBufferFrames = (byte)Mathf.Clamp(jumpBufferFrames, 1, 255);
		}
		int halfWidth;
		if (reference.OnBranch)
		{
			if (!BranchExists(in s, reference.BranchRow, reference.BranchCol, out var _, out var _, out halfWidth))
			{
				reference.BranchRow = -1;
				reference.VelX = 0;
				reference.VelY = 0;
			}
			else if (num != 0)
			{
				Jump(ref s, ref reference, num, withAudio);
			}
			else
			{
				if (reference.JumpBufferFrames <= 0)
				{
					return;
				}
				Jump(ref s, ref reference, reference.JumpBufferDir, withAudio);
			}
		}
		if (reference.JumpBufferFrames > 0)
		{
			reference.JumpBufferFrames--;
		}
		if (num != 0)
		{
			reference.Facing = (sbyte)num;
			if (reference.VelX * num < maxAirSpeed)
			{
				reference.VelX = Mathf.Min(reference.VelX * num + airAccel, maxAirSpeed) * num;
			}
		}
		else
		{
			reference.VelX = ((reference.VelX > 0) ? Mathf.Max(reference.VelX - airDrag, 0) : Mathf.Min(reference.VelX + airDrag, 0));
		}
		reference.VelY = Mathf.Max(reference.VelY - gravity, -maxFallSpeed);
		int y2 = reference.Y;
		reference.X += reference.VelX;
		reference.Y += reference.VelY;
		int num2 = screenHalfSize.x - climberHalfWidth;
		if (reference.X < -num2 || reference.X > num2)
		{
			reference.X = Mathf.Clamp(reference.X, -num2, num2);
			reference.VelX = 0;
		}
		if (reference.VelY > 0)
		{
			return;
		}
		int num3 = -1;
		int branchCol = 0;
		int num4 = int.MinValue;
		for (int i = s.FirstRow; i < s.FirstRow + 16; i++)
		{
			int num5 = RowY(in s, i);
			if (num5 > y2 || num5 < reference.Y || num5 <= num4)
			{
				continue;
			}
			bool flag3 = IsStartRow(in s, i);
			int num6 = RowCount(in s, i);
			for (int j = 0; j < num6; j++)
			{
				if ((!flag3 || j == p) && BranchExists(in s, i, j, out var x2, out halfWidth, out var halfWidth2) && Mathf.Abs(reference.X - x2) <= halfWidth2 + grabReach)
				{
					num3 = i;
					branchCol = j;
					num4 = num5;
					break;
				}
			}
		}
		if (num3 >= 0)
		{
			reference.Y = num4;
			reference.VelX = 0;
			reference.VelY = 0;
			reference.BranchRow = num3;
			reference.BranchCol = branchCol;
			PlaySound(MonkeClimbSound.Land, withAudio);
		}
	}

	private void Jump(ref MonkeClimbSimState s, ref MonkeClimber c, int dir, bool withAudio)
	{
		if (c.OnBranch)
		{
			SetBranchUsed(ref s, c.BranchRow, c.BranchCol);
			c.BranchRow = -1;
		}
		c.VelX = dir * jumpSpeed;
		c.VelY = jumpSpeed;
		c.Facing = (sbyte)dir;
		c.JumpBufferFrames = 0;
		PlaySound(MonkeClimbSound.Jump, withAudio);
	}

	private void HandleCollisions(ref MonkeClimbSimState s, int numPlayers, ArcadeButtons[] playerInputs, bool withAudio)
	{
		for (int i = 0; i < numPlayers; i++)
		{
			for (int j = i + 1; j < numPlayers; j++)
			{
				MonkeClimber c = MonkeClimbSimState.GetPlayer(in s, i);
				MonkeClimber c2 = MonkeClimbSimState.GetPlayer(in s, j);
				if (c.Status != 1 || c2.Status != 1 || IsWaitingToStart(in s, in c) || IsWaitingToStart(in s, in c2) || Mathf.Abs(c.X - c2.X) >= 2 * climberHalfWidth || Mathf.Abs(c.Y - c2.Y) >= climberHeight)
				{
					continue;
				}
				int num = ((c2.Y > c.Y) ? j : i);
				int idx = ((num == i) ? j : i);
				if (MonkeClimbSimState.GetPlayer(in s, num).VelY <= MonkeClimbSimState.GetPlayer(in s, idx).VelY)
				{
					ref MonkeClimber reference = ref MonkeClimbSimState.Player(ref s, num);
					int num2 = InputDir(playerInputs[num]);
					if (num2 == 0)
					{
						num2 = ((reference.VelX == 0) ? reference.Facing : ((reference.VelX > 0) ? 1 : (-1)));
					}
					if (num2 == 0)
					{
						num2 = 1;
					}
					Jump(ref s, ref reference, num2, withAudio);
					PlaySound(MonkeClimbSound.Bump, withAudio);
				}
			}
		}
	}

	private void Scroll(ref MonkeClimbSimState s)
	{
		int num = Mathf.Min(minScrollSpeed + s.CameraY / scrollRampDivisor, maxScrollSpeed);
		int num2 = s.CameraY + screenHalfSize.y;
		int num3 = 0;
		int num4 = 0;
		int num5 = int.MinValue;
		for (int i = 0; i < 4; i++)
		{
			MonkeClimber c = MonkeClimbSimState.GetPlayer(in s, i);
			if (c.Status == 1 && !IsWaitingToStart(in s, in c))
			{
				num3++;
				if (c.Y > num2)
				{
					num4++;
				}
				num5 = Mathf.Max(num5, c.Y);
			}
		}
		if (num3 > 0)
		{
			num += catchUpSpeed * num4 / num3;
		}
		else if (s.Multiplayer)
		{
			num = Mathf.Max(num, respawnScrollSpeed);
		}
		s.CameraY += num;
		if (num3 > 0)
		{
			s.CameraY = Mathf.Max(s.CameraY, num5 + climberHeight - 2 * screenHalfSize.y);
		}
		int num6 = Mathf.Max(0, (s.CameraY - startRowY - rowJitter) / rowSpacing - 1);
		if (num6 > s.FirstRow)
		{
			int num7 = num6 - s.FirstRow;
			s.UsedBranches = ((num7 >= 16) ? 0 : (s.UsedBranches >> num7 * 4));
			s.FirstRow = num6;
		}
	}

	private static int InputDir(ArcadeButtons buttons)
	{
		return (buttons.HasFlag(ArcadeButtons.RIGHT) ? 1 : 0) - (buttons.HasFlag(ArcadeButtons.LEFT) ? 1 : 0);
	}

	private static uint Hash(uint seed, int a, int b)
	{
		int num = (int)(seed ^ (uint)(a * -1640531535)) ^ (b * -2048144777);
		int num2 = (num ^ (num >>> 15)) * 739982445;
		int num3 = (num2 ^ (num2 >>> 12)) * 695872825;
		return (uint)(num3 ^ (num3 >>> 15));
	}

	private int RowScore(int row)
	{
		return (startRowY + row * rowSpacing - screenHalfSize.y) / unitsPerScore;
	}

	private int SpawnRowForIndex(int k)
	{
		return (int)(((long)k * (long)respawnIntervalScore * unitsPerScore + screenHalfSize.y - startRowY + rowSpacing - 1) / rowSpacing);
	}

	private int NextSpawnRowAfter(int row)
	{
		return SpawnRowForIndex(Mathf.Max(0, RowScore(row)) / respawnIntervalScore + 1);
	}

	private bool IsStartRow(in MonkeClimbSimState s, int row)
	{
		if (row == 0)
		{
			return true;
		}
		if (!s.Multiplayer)
		{
			return false;
		}
		int num = RowScore(row);
		if (num >= respawnIntervalScore)
		{
			return SpawnRowForIndex(num / respawnIntervalScore) == row;
		}
		return false;
	}

	internal int RowCount(in MonkeClimbSimState s, int row)
	{
		if (IsStartRow(in s, row))
		{
			return 4;
		}
		int num = RowScore(row);
		if (num >= extremeFromScore && !s.Multiplayer)
		{
			int a = row / extremeBlockRows;
			if (row % extremeBlockRows != (int)(Hash(s.Seed, a, 102) % (uint)extremeBlockRows))
			{
				return 0;
			}
			return 1;
		}
		int num2;
		int num3;
		if (num < easyUntilScore)
		{
			num2 = easyMinBranchesPerRow;
			num3 = easyMaxBranchesPerRow;
		}
		else if (num >= hardFromScore && !s.Multiplayer)
		{
			num2 = hardMinBranchesPerRow;
			num3 = hardMaxBranchesPerRow;
		}
		else
		{
			num2 = minBranchesPerRow;
			num3 = maxBranchesPerRow;
		}
		return num2 + (int)(Hash(s.Seed, row, 100) % (uint)(num3 - num2 + 1));
	}

	internal int RowY(in MonkeClimbSimState s, int row)
	{
		if (row == 0)
		{
			return startRowY;
		}
		return startRowY + row * rowSpacing + (int)(Hash(s.Seed, row, 101) % (uint)(2 * rowJitter + 1)) - rowJitter;
	}

	private void BranchShape(in MonkeClimbSimState s, int row, int col, int count, out int x, out int halfWidth)
	{
		int num = 2 * screenHalfSize.x / count;
		int num2 = -screenHalfSize.x + col * num;
		if (IsStartRow(in s, row))
		{
			halfWidth = Mathf.Min(startBranchHalfWidth, num / 2);
			x = num2 + num / 2;
			return;
		}
		halfWidth = branchHalfWidthMin + (int)(Hash(s.Seed, row, col * 2) % (uint)(branchHalfWidthMax - branchHalfWidthMin + 1));
		halfWidth = Mathf.Min(halfWidth, num / 2);
		int num3 = num - 2 * halfWidth;
		x = num2 + halfWidth + (int)(Hash(s.Seed, row, col * 2 + 1) % (uint)(num3 + 1));
	}

	internal bool BranchExists(in MonkeClimbSimState s, int row, int col, out int x, out int y, out int halfWidth)
	{
		x = 0;
		y = 0;
		halfWidth = 0;
		if (row < s.FirstRow || row >= s.FirstRow + 16)
		{
			return false;
		}
		int num = RowCount(in s, row);
		if (col < 0 || col >= num)
		{
			return false;
		}
		if (IsStartRow(in s, row))
		{
			MonkeClimber player = MonkeClimbSimState.GetPlayer(in s, col);
			if (player.Status == 0 || player.SpawnRow != row)
			{
				return false;
			}
		}
		if ((s.UsedBranches & BranchBit(in s, row, col)) != 0L)
		{
			return false;
		}
		y = RowY(in s, row);
		if (y < s.CameraY)
		{
			return false;
		}
		BranchShape(in s, row, col, num, out x, out halfWidth);
		return true;
	}

	private static ulong BranchBit(in MonkeClimbSimState s, int row, int col)
	{
		return (ulong)(1L << (row - s.FirstRow) * 4 + col);
	}

	private static void SetBranchUsed(ref MonkeClimbSimState s, int row, int col)
	{
		if (row >= s.FirstRow && row < s.FirstRow + 16 && col >= 0 && col < 4)
		{
			s.UsedBranches |= BranchBit(in s, row, col);
		}
	}
}
