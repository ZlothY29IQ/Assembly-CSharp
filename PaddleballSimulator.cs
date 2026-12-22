using Photon.Pun;
using UnityEngine;

public class PaddleballSimulator : MonoBehaviour, IArcadeSimulator<PaddleballSimState>, IArcadeSimulator
{
	[SerializeField]
	private int paddleSpeed = 17;

	[SerializeField]
	private int initialBallSpeed = 2;

	[SerializeField]
	private int ballSpeedBoost = 1;

	[SerializeField]
	private int ballDeflectDivisor = 16;

	[SerializeField]
	private int ballDeflectMax = 16;

	[SerializeField]
	private int MaxScore = 10;

	[SerializeField]
	private Vector2Int tableHalfSize;

	[SerializeField]
	private Vector2Int ballHalfSize;

	[SerializeField]
	private Vector2Int paddleHalfSize;

	[Tooltip("Each paddle's X position, in player order. (PaddleballView places the paddle visuals at these.)")]
	[SerializeField]
	private int[] paddleX = new int[4] { -7000, -1930, 1930, 7000 };

	private Vector2Int tableSizeBall;

	private Vector2Int tableSizePaddle;

	private Vector2Int ballPaddleCollisionSize;

	private RollbackGameEngine<PaddleballSimState> rollbackEngine;

	[SerializeField]
	private ArcadeMachineJoystickNetworkState[] sticks;

	private PaddleballView view;

	public int currentFrame => rollbackEngine.currentFrame;

	public ArcadeMachineJoystickNetworkState[] InputChannels => sticks;

	private void Start()
	{
		rollbackEngine = new RollbackGameEngine<PaddleballSimState>(this, sticks);
		if (paddleX.Length < sticks.Length)
		{
			Debug.LogError($"PaddleballSimulator on {name} has {sticks.Length} sticks but only {paddleX.Length} paddleX positions", this);
		}
		tableSizeBall = tableHalfSize - ballHalfSize;
		tableSizePaddle = tableHalfSize - paddleHalfSize;
		ballPaddleCollisionSize = ballHalfSize + paddleHalfSize;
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

	internal int GetPaddleX(int player)
	{
		if (player < 0 || player >= paddleX.Length)
		{
			return 0;
		}
		return paddleX[player];
	}

	public void SetView(PaddleballView newView)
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

	public void ClearView(PaddleballView oldView)
	{
		if (view == oldView)
		{
			view = null;
		}
	}

	public void Display(PaddleballSimState gameState)
	{
		if (view != null)
		{
			view.Display(in gameState);
		}
	}

	internal static bool IsPaddleActive(in PaddleballSimState gameState, int player)
	{
		return (gameState.ActivePaddles & (1 << player)) != 0;
	}

	public void StartGame()
	{
		rollbackEngine.StartGame(new PaddleballSimState
		{
			GameActive = false,
			BallSpeed = initialBallSpeed
		});
	}

	private void StartMatch(ref PaddleballSimState gameState, int frame)
	{
		gameState.GameActive = true;
		gameState.ScoreL = 0;
		gameState.ScoreR = 0;
		gameState.BallPos = Vector2Int.zero;
		gameState.BallSpeed = initialBallSpeed;
		gameState.BallTrajectory = new Vector2Int(((frame & 1) == 0) ? 75 : (-75), frame * 31 % 51 - 25);
	}

	public void JoinGameInProgress(double anchorFrameTimestamp, int anchorFrame, object[] anchorFrameData)
	{
		PaddleballSimState anchorState = default;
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

	public void Tick(ref PaddleballSimState gameState, ArcadeButtons[] playerInputs, ArcadeButtons[] playerInputsLastFrame, int frame, bool withAudio = false)
	{
		bool flag = false;
		gameState.ActivePaddles = 0;
		for (int i = 0; i < playerInputs.Length; i++)
		{
			if (playerInputs[i].HasFlag(ArcadeButtons.GRAB))
			{
				gameState.ActivePaddles |= 1 << i;
				if (!playerInputsLastFrame[i].HasFlag(ArcadeButtons.GRAB))
				{
					flag = true;
				}
			}
		}
		if (!gameState.GameActive)
		{
			if (!flag)
			{
				return;
			}
			StartMatch(ref gameState, frame);
		}
		Vector2Int ballPos = gameState.BallPos;
		Vector2Int ballTrajectory = gameState.BallTrajectory;
		Vector2Int vector2Int = new Vector2Int(gameState.BallTrajectory.x * gameState.BallSpeed / 100, gameState.BallTrajectory.y * gameState.BallSpeed / 100);
		gameState.BallPos.x += vector2Int.x;
		gameState.BallPos.y += vector2Int.y;
		if (gameState.BallPos.y > tableSizeBall.y)
		{
			gameState.BallPos.y = tableSizeBall.y;
			gameState.BallTrajectory.y = -gameState.BallTrajectory.y;
			PlaySound(PaddleballSound.WallBounce, withAudio);
		}
		if (gameState.BallPos.y < -tableSizeBall.y)
		{
			gameState.BallPos.y = -tableSizeBall.y;
			gameState.BallTrajectory.y = -gameState.BallTrajectory.y;
			PlaySound(PaddleballSound.WallBounce, withAudio);
		}
		if (gameState.BallPos.x > tableSizeBall.x)
		{
			gameState.BallPos.x = tableSizeBall.x;
			gameState.BallTrajectory.x = -gameState.BallTrajectory.x;
			gameState.ScoreL++;
			if (gameState.ScoreL >= MaxScore)
			{
				gameState.GameActive = false;
				PlaySound(PaddleballSound.WinGame, withAudio);
				return;
			}
			PlaySound(PaddleballSound.Score, withAudio);
			gameState.BallSpeed = initialBallSpeed + ballSpeedBoost * Mathf.Min(gameState.ScoreL, gameState.ScoreR);
		}
		if (gameState.BallPos.x < -tableSizeBall.x)
		{
			gameState.BallPos.x = -tableSizeBall.x;
			gameState.BallTrajectory.x = -gameState.BallTrajectory.x;
			gameState.ScoreR++;
			if (gameState.ScoreR >= MaxScore)
			{
				gameState.GameActive = false;
				PlaySound(PaddleballSound.WinGame, withAudio);
				return;
			}
			PlaySound(PaddleballSound.Score, withAudio);
			gameState.BallSpeed = initialBallSpeed + ballSpeedBoost * Mathf.Min(gameState.ScoreL, gameState.ScoreR);
		}
		for (int j = 0; j < playerInputs.Length; j++)
		{
			ArcadeButtons arcadeButtons = playerInputs[j];
			int num = j switch
			{
				0 => gameState.P0Y, 
				1 => gameState.P1Y, 
				2 => gameState.P2Y, 
				3 => gameState.P3Y, 
				_ => 0, 
			};
			if (arcadeButtons.HasFlag(ArcadeButtons.UP))
			{
				num += paddleSpeed;
			}
			else if (arcadeButtons.HasFlag(ArcadeButtons.DOWN))
			{
				num -= paddleSpeed;
			}
			num = Mathf.Clamp(num, -tableSizePaddle.y, tableSizePaddle.y);
			switch (j)
			{
			case 0:
				gameState.P0Y = num;
				break;
			case 1:
				gameState.P1Y = num;
				break;
			case 2:
				gameState.P2Y = num;
				break;
			case 3:
				gameState.P3Y = num;
				break;
			}
			int num2 = GetPaddleX(j);
			if (IsPaddleActive(in gameState, j) && Mathf.Abs(gameState.BallPos.x - num2) < ballPaddleCollisionSize.x && Mathf.Abs(gameState.BallPos.y - num) < ballPaddleCollisionSize.y)
			{
				gameState.BallTrajectory.y = Mathf.Clamp((gameState.BallPos.y - num) / ballDeflectDivisor, -ballDeflectMax, ballDeflectMax);
				gameState.BallTrajectory.x = Mathf.RoundToInt(Mathf.Sqrt(10000 - gameState.BallTrajectory.y * gameState.BallTrajectory.y));
				gameState.BallTrajectory.x = 100 - (100 - gameState.BallTrajectory.x) / 2;
				if (j > 1)
				{
					gameState.BallTrajectory.x = -gameState.BallTrajectory.x;
				}
				if (ballTrajectory.x > 0 != gameState.BallTrajectory.x > 0)
				{
					PlaySound(PaddleballSound.PaddleBounce, withAudio);
					gameState.BallSpeed += ballSpeedBoost;
				}
				else if (gameState.BallPos.x < num2 != ballPos.x < num2)
				{
					gameState.BallSpeed += ballSpeedBoost;
				}
			}
		}
	}

	private void PlaySound(PaddleballSound sound, bool withAudio)
	{
		if (withAudio && view != null)
		{
			view.PlaySound(sound);
		}
	}
}
