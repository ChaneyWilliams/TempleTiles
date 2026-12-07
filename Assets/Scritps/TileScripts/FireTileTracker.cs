using UnityEngine;

public class FireTileTracker : MonoBehaviour
{
    public int TTL = 255;

    public void BurnOut()
    {
        if (TTL > 5)
            return;
        TTL--;
        if (TTL <= 0)
        {
            LivesCounter.instance.PlayRandomClip("FireDies");
            GameManager.instance.map.SetTile(Vector3Int.FloorToInt(transform.position), GameManager.instance.GetTileBase(0));
        }
    }

    public void SetFireTTL(int newTTL)
    {
        TTL = newTTL;
    }
}
