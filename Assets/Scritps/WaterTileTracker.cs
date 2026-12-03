using UnityEngine;

public class WaterTileTracker : MonoBehaviour
{
    [SerializeField] private bool isSourceTile = true;

    public bool IsSourceTile => isSourceTile;

    public void SetSourceTile(bool isSource)
    {
        isSourceTile = isSource;
    }
}
