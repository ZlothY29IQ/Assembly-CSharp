using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;

public class MonkeClimbView : MonoBehaviour, IArcadeView
{
	[Header("Visuals")]
	[SerializeField]
	private GameObject[] climberVisuals;

	[SerializeField]
	private Sprite sittingSprite;

	[SerializeField]
	private Sprite jumpingSprite;

	[SerializeField]
	private Sprite sittingLocalSprite;

	[SerializeField]
	private Sprite jumpingLocalSprite;

	[SerializeField]
	private GameObject branchTemplate;

	[SerializeField]
	private float branchTemplateWidth = 1f;

	[SerializeField]
	private GameObject titleVisual;

	[SerializeField]
	private TextMeshPro scoreVisual;

	[SerializeField]
	private TextMeshPro messageVisual;

	[SerializeField]
	private float visualScale = 0.0004f;

	[SerializeField]
	private int climberVisualOffsetY;

	[SerializeField]
	private int branchVisualOffsetY;

	[SerializeField]
	private Color[] playerColors = new Color[4]
	{
		new Color(0f, 1f, 0f),
		new Color(0.75f, 0f, 1f),
		new Color(1f, 0.6f, 0f),
		new Color(0f, 0.8f, 1f)
	};

	[Header("Audio")]
	[SerializeField]
	private AudioSource audioSource;

	[SerializeField]
	private AudioClip startSound;

	[SerializeField]
	private AudioClip jumpSound;

	[SerializeField]
	private AudioClip landSound;

	[SerializeField]
	private AudioClip bumpSound;

	[SerializeField]
	private AudioClip fallSound;

	[SerializeField]
	private AudioClip gameOverSound;

	[SerializeField]
	private AudioClip respawnSound;

	[SerializeField]
	private AudioClip scoreSound;

	[SerializeField]
	private AudioClip winSound;

	[SerializeField]
	private AudioSource musicSource;

	private MonkeClimbSimulator sim;

	private ArcadeMachineSceneLink link;

	private readonly List<Transform> branchPool = new List<Transform>();

	private Vector3 branchBaseScale;

	private SpriteRenderer[] climberRenderers;

	private Vector3[] climberHomePositions;

	private string[] playerColorHex;

	private TMP_Text titleText;

	private Color titleBaseColor;

	private long lastDisplayedScoreKey = -1L;

	private int lastDisplayedMessageKey = -1;

	private readonly StringBuilder scoreText = new StringBuilder();

	private void Awake()
	{
		playerColorHex = new string[4];
		for (int i = 0; i < playerColorHex.Length; i++)
		{
			playerColorHex[i] = ColorUtility.ToHtmlStringRGB((i < playerColors.Length) ? playerColors[i] : Color.white);
		}
		if (branchTemplate != null)
		{
			branchBaseScale = branchTemplate.transform.localScale;
			branchTemplate.SetActive(value: false);
		}
		titleText = ((titleVisual != null) ? titleVisual.GetComponentInChildren<TMP_Text>(includeInactive: true) : null);
		if (titleText != null)
		{
			titleBaseColor = titleText.color;
		}
		climberRenderers = new SpriteRenderer[climberVisuals.Length];
		climberHomePositions = new Vector3[climberVisuals.Length];
		for (int j = 0; j < climberVisuals.Length; j++)
		{
			climberHomePositions[j] = climberVisuals[j].transform.localPosition;
			climberRenderers[j] = climberVisuals[j].GetComponentInChildren<SpriteRenderer>(includeInactive: true);
			if (climberRenderers[j] != null && j < playerColors.Length)
			{
				climberRenderers[j].color = playerColors[j];
			}
		}
		ShowTitleOnly();
	}

	public void Bind(ArcadeMachine machine, ArcadeMachineSceneLink link)
	{
		Unbind();
		sim = machine.GetComponent<MonkeClimbSimulator>();
		if (sim == null)
		{
			Debug.LogError("MonkeClimbView on " + name + ": " + machine.name + " has no MonkeClimbSimulator", this);
		}
		else
		{
			this.link = link;
			lastDisplayedScoreKey = -1L;
			lastDisplayedMessageKey = -1;
			sim.SetView(this);
		}
	}

	public void Unbind()
	{
		if (sim != null)
		{
			sim.ClearView(this);
		}
		sim = null;
		link = null;
		ShowTitleOnly();
	}

	public void PlaySound(MonkeClimbSound sound)
	{
		AudioClip audioClip = sound switch
		{
			MonkeClimbSound.Start => startSound, 
			MonkeClimbSound.Jump => jumpSound, 
			MonkeClimbSound.Land => landSound, 
			MonkeClimbSound.Bump => bumpSound, 
			MonkeClimbSound.Fall => fallSound, 
			MonkeClimbSound.GameOver => gameOverSound, 
			MonkeClimbSound.Respawn => respawnSound, 
			MonkeClimbSound.Score => scoreSound, 
			MonkeClimbSound.Win => winSound, 
			_ => null, 
		};
		if (audioClip != null && audioSource != null)
		{
			audioSource.PlayOneShot(audioClip);
		}
	}

	public void Display(in MonkeClimbSimState s)
	{
		if (sim == null)
		{
			return;
		}
		Vector2Int screenHalfSize = sim.ScreenHalfSize;
		int unitsPerScore = sim.UnitsPerScore;
		SetVisible(titleVisual, !s.GameActive);
		SetVisible((scoreVisual != null) ? scoreVisual.gameObject : null, visible: true);
		SetMusicPlaying(s.GameActive && s.Countdown <= 0);
		if (titleText != null)
		{
			Color color = ((!s.GameActive && s.WinnerNumber > 0 && s.WinnerNumber <= playerColors.Length) ? playerColors[s.WinnerNumber - 1] : titleBaseColor);
			if (titleText.color != color)
			{
				titleText.color = color;
			}
		}
		int num = 0;
		if (s.GameActive)
		{
			int num2 = s.CameraY + 2 * screenHalfSize.y;
			for (int i = s.FirstRow; i < s.FirstRow + 16; i++)
			{
				if (sim.RowY(in s, i) > num2)
				{
					continue;
				}
				int num3 = sim.RowCount(in s, i);
				for (int j = 0; j < num3; j++)
				{
					if (sim.BranchExists(in s, i, j, out var x, out var y, out var halfWidth))
					{
						Transform branchVisual = GetBranchVisual(num++);
						if (!(branchVisual == null))
						{
							SetVisible(branchVisual.gameObject, visible: true);
							branchVisual.localPosition = new Vector3((float)x * visualScale, ToScreenY(in s, y + branchVisualOffsetY), branchVisual.localPosition.z);
							branchVisual.localScale = new Vector3((float)(2 * halfWidth) * visualScale / branchTemplateWidth, branchBaseScale.y, branchBaseScale.z);
						}
					}
				}
			}
		}
		for (int k = num; k < branchPool.Count; k++)
		{
			SetVisible(branchPool[k].gameObject, visible: false);
		}
		for (int l = 0; l < climberVisuals.Length; l++)
		{
			MonkeClimber player = MonkeClimbSimState.GetPlayer(in s, l);
			bool flag = !s.GameActive && s.WinnerNumber == l + 1;
			bool flag2 = flag || (s.GameActive && l < 4 && player.Status == 1);
			SetVisible(climberVisuals[l], flag2);
			if (!flag2)
			{
				continue;
			}
			Transform transform = climberVisuals[l].transform;
			bool flag3;
			if (flag)
			{
				transform.localPosition = climberHomePositions[l];
				flag3 = true;
			}
			else
			{
				transform.localPosition = new Vector3((float)player.X * visualScale, ToScreenY(in s, player.Y + climberVisualOffsetY), transform.localPosition.z);
				flag3 = player.OnBranch;
			}
			SpriteRenderer spriteRenderer = climberRenderers[l];
			if (spriteRenderer != null)
			{
				ArcadeMachineJoystick arcadeMachineJoystick = ((link != null) ? link.GetJoystick(l) : null);
				bool flag4 = arcadeMachineJoystick != null && arcadeMachineJoystick.heldByLocalPlayer;
				Sprite sprite;
				if (flag3)
				{
					sprite = (flag4 ? sittingLocalSprite : sittingSprite);
				}
				else
				{
					sprite = (flag4 ? jumpingLocalSprite : jumpingSprite);
				}
				if (sprite != null && spriteRenderer.sprite != sprite)
				{
					spriteRenderer.sprite = sprite;
				}
				bool flag5 = !flag3 && player.Facing < 0;
				if (spriteRenderer.flipX != flag5)
				{
					spriteRenderer.flipX = flag5;
				}
			}
		}
		if (scoreVisual != null)
		{
			long num4;
			if (s.Multiplayer)
			{
				num4 = 4611686018427387904L;
				for (int m = 0; m < 4; m++)
				{
					MonkeClimber player2 = MonkeClimbSimState.GetPlayer(in s, m);
					if (player2.Status != 0)
					{
						num4 |= (long)Mathf.Min(player2.Score + 1, 255) << m * 8;
					}
				}
			}
			else
			{
				int num5 = s.CameraY / unitsPerScore;
				int num6 = Mathf.Max(s.HighScore, (!s.GameActive) ? s.CameraY : 0) / unitsPerScore;
				num4 = ((long)num5 << 32) | ((long)num6 << 1) | (s.GameActive ? 1 : 0);
			}
			if (num4 != lastDisplayedScoreKey)
			{
				scoreVisual.text = (s.Multiplayer ? MultiplayerScoreText(in s) : SinglePlayerScoreText(in s, unitsPerScore));
				lastDisplayedScoreKey = num4;
			}
		}
		if (messageVisual != null)
		{
			int num7 = -1;
			if (s.GameActive && s.Countdown > 0)
			{
				num7 = Mathf.CeilToInt((float)s.Countdown * sim.FrameDuration);
			}
			else if (!s.GameActive && s.WinnerNumber > 0)
			{
				num7 = 1000 + s.WinnerNumber;
			}
			SetVisible(messageVisual.gameObject, num7 >= 0);
			if (num7 >= 0 && num7 != lastDisplayedMessageKey)
			{
				messageVisual.text = ((num7 >= 1000) ? $"<color=#{playerColorHex[s.WinnerNumber - 1]}>P{s.WinnerNumber} WINS!</color>" : $"GET READY\n{num7}");
				lastDisplayedMessageKey = num7;
			}
		}
	}

	public void ShowTitleOnly()
	{
		SetVisible(titleVisual, visible: true);
		SetMusicPlaying(playing: false);
		if (titleText != null && titleText.color != titleBaseColor)
		{
			titleText.color = titleBaseColor;
		}
		SetVisible((scoreVisual != null) ? scoreVisual.gameObject : null, visible: false);
		SetVisible((messageVisual != null) ? messageVisual.gameObject : null, visible: false);
		for (int i = 0; i < climberVisuals.Length; i++)
		{
			SetVisible(climberVisuals[i], visible: false);
		}
		foreach (Transform item in branchPool)
		{
			SetVisible(item.gameObject, visible: false);
		}
		lastDisplayedScoreKey = -1L;
		lastDisplayedMessageKey = -1;
	}

	private string SinglePlayerScoreText(in MonkeClimbSimState s, int unitsPerScore)
	{
		int num = s.CameraY / unitsPerScore;
		int num2 = Mathf.Max(s.HighScore, (!s.GameActive) ? s.CameraY : 0) / unitsPerScore;
		if (!s.GameActive && num2 != 0)
		{
			return $"{num}m  BEST {num2}m";
		}
		return $"{num}m";
	}

	private string MultiplayerScoreText(in MonkeClimbSimState s)
	{
		scoreText.Clear();
		for (int i = 0; i < 4; i++)
		{
			MonkeClimber player = MonkeClimbSimState.GetPlayer(in s, i);
			if (player.Status != 0)
			{
				if (scoreText.Length > 0)
				{
					scoreText.Append("  ");
				}
				scoreText.Append("<color=#").Append(playerColorHex[i]).Append('>')
					.Append(player.Score)
					.Append("</color>");
			}
		}
		return scoreText.ToString();
	}

	private void SetMusicPlaying(bool playing)
	{
		if (!(musicSource == null) && musicSource.isPlaying != playing)
		{
			if (playing)
			{
				musicSource.Play();
			}
			else
			{
				musicSource.Stop();
			}
		}
	}

	private float ToScreenY(in MonkeClimbSimState s, int worldY)
	{
		return (float)(worldY - s.CameraY - sim.ScreenHalfSize.y) * visualScale;
	}

	private Transform GetBranchVisual(int idx)
	{
		if (branchTemplate == null)
		{
			return null;
		}
		while (branchPool.Count <= idx)
		{
			GameObject gameObject = Object.Instantiate(branchTemplate, branchTemplate.transform.parent);
			gameObject.SetActive(value: false);
			branchPool.Add(gameObject.transform);
		}
		return branchPool[idx];
	}

	private static void SetVisible(GameObject obj, bool visible)
	{
		if (obj != null && obj.activeSelf != visible)
		{
			obj.SetActive(visible);
		}
	}
}
