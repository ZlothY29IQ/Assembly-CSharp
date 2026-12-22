using GorillaExtensions;
using TMPro;
using UnityEngine;

public class PaddleballView : MonoBehaviour, IArcadeView
{
	[SerializeField]
	private GameObject[] paddleVisuals;

	[SerializeField]
	private GameObject ballVisual;

	[SerializeField]
	private GameObject titleVisual;

	[SerializeField]
	private TextMeshPro scoreVisual;

	[SerializeField]
	private float visualScale = 0.0005f;

	[Header("Audio")]
	[SerializeField]
	private AudioSource audioSource;

	[SerializeField]
	private AudioClip wallBounceSound;

	[SerializeField]
	private AudioClip paddleBounceSound;

	[SerializeField]
	private AudioClip scoreSound;

	[SerializeField]
	private AudioClip winGameSound;

	private PaddleballSimulator sim;

	private int lastDisplayedScoreL = -1;

	private int lastDisplayedScoreR = -1;

	private void Awake()
	{
		ShowTitleOnly();
	}

	public void Bind(ArcadeMachine machine, ArcadeMachineSceneLink link)
	{
		Unbind();
		sim = machine.GetComponent<PaddleballSimulator>();
		if (sim == null)
		{
			Debug.LogError("PaddleballView on " + name + ": " + machine.name + " has no PaddleballSimulator", this);
			return;
		}
		for (int i = 0; i < paddleVisuals.Length; i++)
		{
			Transform transform = paddleVisuals[i].transform;
			transform.localPosition = transform.localPosition.WithX((float)sim.GetPaddleX(i) * visualScale);
		}
		lastDisplayedScoreL = -1;
		lastDisplayedScoreR = -1;
		sim.SetView(this);
	}

	public void Unbind()
	{
		if (sim != null)
		{
			sim.ClearView(this);
		}
		sim = null;
		ShowTitleOnly();
	}

	public void PlaySound(PaddleballSound sound)
	{
		AudioClip audioClip = sound switch
		{
			PaddleballSound.WallBounce => wallBounceSound, 
			PaddleballSound.PaddleBounce => paddleBounceSound, 
			PaddleballSound.Score => scoreSound, 
			PaddleballSound.WinGame => winGameSound, 
			_ => null, 
		};
		if (audioClip != null && audioSource != null)
		{
			audioSource.PlayOneShot(audioClip);
		}
	}

	public void Display(in PaddleballSimState gameState)
	{
		SetVisible(titleVisual, !gameState.GameActive);
		SetVisible(ballVisual, gameState.GameActive);
		SetVisible((scoreVisual != null) ? scoreVisual.gameObject : null, visible: true);
		for (int i = 0; i < paddleVisuals.Length; i++)
		{
			SetVisible(paddleVisuals[i], gameState.GameActive && PaddleballSimulator.IsPaddleActive(in gameState, i));
		}
		if (ballVisual != null)
		{
			ballVisual.transform.localPosition = new Vector3((float)gameState.BallPos.x * visualScale, (float)gameState.BallPos.y * visualScale, ballVisual.transform.localPosition.z);
		}
		for (int j = 0; j < paddleVisuals.Length && j < 4; j++)
		{
			int num = j switch
			{
				0 => gameState.P0Y, 
				1 => gameState.P1Y, 
				2 => gameState.P2Y, 
				_ => gameState.P3Y, 
			};
			Transform transform = paddleVisuals[j].transform;
			transform.localPosition = transform.localPosition.WithY((float)num * visualScale);
		}
		if (scoreVisual != null && (gameState.ScoreL != lastDisplayedScoreL || gameState.ScoreR != lastDisplayedScoreR))
		{
			scoreVisual.text = $"<color=#00FF00>{gameState.ScoreL}</color> <color=#C000FF>{gameState.ScoreR}</color>";
			lastDisplayedScoreL = gameState.ScoreL;
			lastDisplayedScoreR = gameState.ScoreR;
		}
	}

	public void ShowTitleOnly()
	{
		SetVisible(titleVisual, visible: true);
		SetVisible(ballVisual, visible: false);
		SetVisible((scoreVisual != null) ? scoreVisual.gameObject : null, visible: false);
		for (int i = 0; i < paddleVisuals.Length; i++)
		{
			SetVisible(paddleVisuals[i], visible: false);
		}
		lastDisplayedScoreL = -1;
		lastDisplayedScoreR = -1;
	}

	private static void SetVisible(GameObject obj, bool visible)
	{
		if (obj != null && obj.activeSelf != visible)
		{
			obj.SetActive(visible);
		}
	}
}
