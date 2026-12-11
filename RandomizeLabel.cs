using TMPro;
using UnityEngine;

[AddComponentMenu("GorillaTag/Cosmetics/Randomize Label")]
public class RandomizeLabel : MonoBehaviour
{
	public TMP_Text label;

	public RandomStrings strings;

	public bool distinct;

	public void Randomize()
	{
		strings.distinct = distinct;
		label.text = strings.NextItem();
	}

	public void RandomizeSeeded(int seed)
	{
		if (!(strings == null) && strings.items != null && strings.items.Length != 0)
		{
			SRand sRand = new SRand(StaticHash.Compute(seed, strings.name.GetStaticHash()));
			label.text = strings.GetItem(sRand.NextInt(strings.items.Length));
		}
	}
}
