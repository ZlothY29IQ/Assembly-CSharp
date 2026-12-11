using System;
using System.Collections.Generic;
using UnityEngine;

namespace GorillaNetworking;

[CreateAssetMenu(fileName = "StartupScreenArt", menuName = "GorillaTag/UI/Startup Screen Art", order = 0)]
public sealed class StartupScreenArt : ScriptableObject
{
	public readonly struct DateRange(int startMonth, int startDay, int endMonth, int endDay, int year = 0)
	{
		public readonly int StartMonth = startMonth;

		public readonly int StartDay = startDay;

		public readonly int EndMonth = endMonth;

		public readonly int EndDay = endDay;

		public readonly int Year = year;

		public static DateRange AllYear => new DateRange(1, 1, 12, 31);

		public bool IsAllYear
		{
			get
			{
				if (Year == 0 && StartMonth == 1 && StartDay == 1 && EndMonth == 12)
				{
					return EndDay == 31;
				}
				return false;
			}
		}

		public bool Contains(DateTime date)
		{
			int num = date.Month * 100 + date.Day;
			int num2 = StartMonth * 100 + StartDay;
			int num3 = EndMonth * 100 + EndDay;
			bool flag = num2 > num3;
			if (Year > 0)
			{
				int num4 = ((flag && num <= num3) ? (Year + 1) : Year);
				if (date.Year != num4)
				{
					return false;
				}
			}
			if (!flag)
			{
				if (num >= num2)
				{
					return num <= num3;
				}
				return false;
			}
			if (num < num2)
			{
				return num <= num3;
			}
			return true;
		}
	}

	public const int MaxWidth = 42;

	public const int MaxHeight = 9;

	[Tooltip("Shown as \"ART BY <creator>\" in the bottom right of the start screen's border")]
	[SerializeField]
	private string creator;

	[Tooltip("Seconds each frame shows for")]
	[SerializeField]
	private float frameTime = 1f;

	[Tooltip("How likely it is to be picked compared with the other art that can show at the same time (e.g. 3 is three times as likely as 1). Raise it for new art so more players see it")]
	[SerializeField]
	[Min(0.01f)]
	private float weight = 1f;

	[Header("Dates it shows on (both ends included; January 1st to December 31st every year for all year)")]
	[Tooltip("The year the dates start in, for art that only shows once (e.g. 2026 for December 18th 2026 to January 1st 2027). 0 for every year")]
	[SerializeField]
	[Min(0f)]
	private int year;

	[SerializeField]
	[Range(1f, 12f)]
	private int startMonth = 1;

	[SerializeField]
	[Range(1f, 31f)]
	private int startDay = 1;

	[SerializeField]
	[Range(1f, 12f)]
	private int endMonth = 12;

	[SerializeField]
	[Range(1f, 31f)]
	private int endDay = 31;

	[Tooltip("Each frame's text, at most 42 columns by 9 rows, in plain ASCII. The frames loop")]
	[SerializeField]
	[TextArea(9, 9)]
	private string[] frames = Array.Empty<string>();

	[Tooltip("The gorillapc.neocities.org link it was imported from, if any, so it can be imported again")]
	[SerializeField]
	private string sourceUrl;

	private string[][] frameLines;

	private int width;

	private int height;

	public string Creator => creator;

	public float FrameTime => Mathf.Max(0.1f, frameTime);

	public float Weight => Mathf.Max(0.01f, weight);

	public string SourceUrl => sourceUrl;

	public DateRange Dates => new DateRange(startMonth, startDay, endMonth, endDay, year);

	public bool IsSeasonal => !Dates.IsAllYear;

	public string[][] Frames
	{
		get
		{
			EnsureFrameLines();
			return frameLines;
		}
	}

	public int Width
	{
		get
		{
			EnsureFrameLines();
			return width;
		}
	}

	public int Height
	{
		get
		{
			EnsureFrameLines();
			return height;
		}
	}

	public bool ShowsOn(DateTime localNow)
	{
		if (Frames.Length != 0)
		{
			return Dates.Contains(localNow);
		}
		return false;
	}

	public int GetFrame(float time)
	{
		return (int)(time / FrameTime) % Frames.Length;
	}

	public void Set(string newCreator, float newFrameTime, DateRange dates, IReadOnlyList<string> newFrames, string newSourceUrl)
	{
		creator = newCreator;
		frameTime = newFrameTime;
		year = dates.Year;
		startMonth = dates.StartMonth;
		startDay = dates.StartDay;
		endMonth = dates.EndMonth;
		endDay = dates.EndDay;
		frames = new string[newFrames.Count];
		for (int i = 0; i < frames.Length; i++)
		{
			frames[i] = newFrames[i];
		}
		sourceUrl = newSourceUrl;
		frameLines = null;
	}

	private void OnValidate()
	{
		frameLines = null;
	}

	private void EnsureFrameLines()
	{
		if (frameLines != null)
		{
			return;
		}
		string[] array = frames ?? Array.Empty<string>();
		frameLines = new string[array.Length][];
		width = 0;
		height = 0;
		for (int i = 0; i < array.Length; i++)
		{
			string[] array2 = SplitFrame(array[i]);
			frameLines[i] = array2;
			height = Mathf.Max(height, array2.Length);
			string[] array3 = array2;
			foreach (string text in array3)
			{
				width = Mathf.Max(width, text.Length);
			}
		}
		width = Mathf.Min(width, 42);
		height = Mathf.Min(height, 9);
	}

	public static string[] SplitFrame(string text)
	{
		if (string.IsNullOrEmpty(text))
		{
			return Array.Empty<string>();
		}
		string[] array = text.Replace("\r\n", "\n").Replace('\r', '\n').Replace("\t", "    ")
			.Split('\n');
		int num = array.Length;
		for (int i = 0; i < array.Length; i++)
		{
			array[i] = array[i].TrimEnd();
		}
		while (num > 0 && array[num - 1].Length == 0)
		{
			num--;
		}
		if (num == array.Length)
		{
			return array;
		}
		string[] array2 = new string[num];
		Array.Copy(array, array2, num);
		return array2;
	}
}
