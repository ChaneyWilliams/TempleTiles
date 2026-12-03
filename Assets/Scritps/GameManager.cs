using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using UnityEngine.Tilemaps;
using UnityEngine.SceneManagement;
using DG.Tweening;
public class GameManager : MonoBehaviour
{
    private const int WaterSourceRange = 2;

    public string levelTitle = "";
    [Header("TurnSystem")]
    public static GameManager instance;
    public GameState currentGameState;
    [SerializeField] private float timeBetweenTurns = 0.1f;
    [SerializeField] private int fireLife = 2;
    [Header("TileManagement")]
    [SerializeField] private List<TileBase> allTiles;
    [SerializeField] private List<TileData> tileDatas;
    [SerializeField] private List<TileBase> numberTiles;
    [SerializeField] private List<TileBase> letterTiles;
    [SerializeField] private ParticleSystem fireParticles;
    [SerializeField] private ParticleSystem waterParticles;
    [SerializeField] private ParticleSystem grassParticles;

    public Tilemap map;
    private Tilemap previewMap;
    private Transform topRowStart;

    private Dictionary<TileBase, TileData> dataFromTile;
    private List<Vector3Int> specialTiles = new List<Vector3Int>();
    private ParticleSystem particlesInstance;
    private Vector3 moveOnesPlace = new Vector3(8.5f, -6.5f, 0.0f);
    private Vector3 movesTensPlace = new Vector3(7.5f, -6.5f, 0.0f);

    private Vector3 livesOnesPlace = new Vector3(-3.5f, -6.5f, 0.0f);
    private Vector3 livesTensPlace = new Vector3(-4.5f, -6.5f, 0.0f);

    private int grassTTL = 2;
    private float typingSpeed = 0.2f;


    private readonly List<Vector3Int> gameOfLifeDirections = new List<Vector3Int>
    {
        new Vector3Int(-1, -1, 0),
        new Vector3Int(-1,  0, 0),
        new Vector3Int(-1,  1, 0),
        new Vector3Int( 0, -1, 0),
        new Vector3Int( 0,  1, 0),
        new Vector3Int( 1, -1, 0),
        new Vector3Int( 1,  0, 0),
        new Vector3Int( 1,  1, 0)
    };


    public enum GameState
    {
        PlayerTurn = 0,
        LevelTurn
    }

    public int moveCounter = 0;
    private bool nextLevelCalled = false;
    private List<Enemy> enemies = new List<Enemy>();

    void Awake()
    {
        if (instance == null)
        {
            instance = this;
        }
        else { Destroy(gameObject); }

    }

    void Start()
    {
        if (map == null)
            map = GameObject.FindWithTag("Tilemap")?.GetComponent<Tilemap>();
        if (previewMap == null)
            previewMap = GameObject.FindWithTag("PreviewMap")?.GetComponent<Tilemap>();
        if (topRowStart == null)
            topRowStart = GameObject.FindGameObjectWithTag("TopRow")?.GetComponent<Transform>();
        dataFromTile = new Dictionary<TileBase, TileData>();

        foreach (TileData tileData in tileDatas)
        {
            foreach (TileBase tile in tileData.tiles)
            {
                if (!dataFromTile.ContainsKey(tile))
                    dataFromTile.Add(tile, tileData);
            }
        }
        GameObject[] stuff = GameObject.FindGameObjectsWithTag("Enemy");

        foreach (GameObject go in stuff)
        {
            enemies.Add(go?.GetComponent<Enemy>());
        }

        //SyncEntireSpecialMaps();
        SetLivesCounterTiles();
        StartCoroutine(SpellLevelTitle());
    }

    public void ChangeGameState(GameState newGameState)
    {
        StartCoroutine(ChangeGameStateRoutine(newGameState));

    }

    private IEnumerator ChangeGameStateRoutine(GameState newGameState)
    {
        currentGameState = newGameState;

        switch (currentGameState)
        {
            case GameState.PlayerTurn:
                if (CheckMoveCounterTiles())
                {
                    SynchMoveCounterTiles();
                    moveCounter = (moveCounter + 1 > 99) ? moveCounter : moveCounter + 1;
                    int ones = moveCounter % 10;
                    int tens = (moveCounter / 10) % 10;
                    map.SetTile(Vector3Int.FloorToInt(moveOnesPlace), numberTiles[ones]);
                    map.SetTile(Vector3Int.FloorToInt(movesTensPlace), numberTiles[tens]);
                }
                if (CheckLivesCounterTiles())
                {
                    SynchLivesCounterTiles();
                    int ones = LivesCounter.instance.GetLives() % 10;
                    int tens = (LivesCounter.instance.GetLives() / 10) % 10;
                    map.SetTile(Vector3Int.FloorToInt(livesOnesPlace), numberTiles[ones]);
                    map.SetTile(Vector3Int.FloorToInt(livesTensPlace), numberTiles[tens]);
                }

                yield break;

            case GameState.LevelTurn:
                yield return new WaitForSeconds(timeBetweenTurns);

                MoveEnemies();
                ChangeEnvironment();

                yield return new WaitForSeconds(timeBetweenTurns);
                ChangeGameState(GameState.PlayerTurn);
                break;
        }
    }

    public TileBase GetTileBase(int tileIndex)
    {
        return allTiles[tileIndex];
    }

    public TileData GetTileFromMap(Vector3 position)
    {
        Vector3Int gridPos = map.WorldToCell(position);

        TileBase tile = map.GetTile(gridPos);

        if (tile == null) return null;
        return dataFromTile[tile];
    }

    public TileBase TileAtPos(Vector3 pos)
    {
        Vector3Int gridPos = map.WorldToCell(pos);
        return map.GetTile(gridPos);
    }

    public void TileChoices(TileData tileInfo, GameObject entered)
    {
        switch (tileInfo.tileState)
        {
            case TileData.TileState.FireTile:
                tileInfo.FireTile(entered);
                break;

            case TileData.TileState.GrassTile:
                tileInfo.GrassTile(entered);
                break;
            case TileData.TileState.WaterTile:
                tileInfo.WaterTile(entered);
                break;
            case TileData.TileState.GoalTile:
                LivesCounter.instance.PlayRandomClip("WinSound");
                tileInfo.GoalTile(entered);
                break;
            case TileData.TileState.NormalTile:
            default:
                break;
        }
    }

    public void MoveEnemies()
    {
        foreach (Enemy enemy in enemies)
            enemy.Move();
    }
    public void ChangeEnvironment()
    {
        specialTiles.Clear();
        bool hasChanged = false;

        BoundsInt bounds = map.cellBounds;

        // PHASE 1: Process environmental interactions first.
        Dictionary<Vector3Int, TileBase> environmentChanges =
            new Dictionary<Vector3Int, TileBase>();
        HashSet<Vector3Int> sourceWaterTiles = new HashSet<Vector3Int>();

        foreach (Vector3Int pos in bounds.allPositionsWithin)
        {
            TileData tile = GetTileFromMap(pos);

            if (tile == null ||
                tile.tileState == TileData.TileState.UITile)
                continue;

            if (tile.tileState == TileData.TileState.FireTile)
            {
                GameObject tileObject = map.GetInstantiatedObject(pos);

                if (tileObject != null)
                {
                    FireTileTracker tracker =
                        tileObject.GetComponent<FireTileTracker>();

                    if (tracker != null)
                        tracker.BurnOut();
                }
            }

            if (tile.tileState == TileData.TileState.WaterTile)
            {
                GameObject tileObject = map.GetInstantiatedObject(pos);
                WaterTileTracker tracker = tileObject != null
                    ? tileObject.GetComponent<WaterTileTracker>()
                    : null;

                if (tracker == null)
                {
                    Debug.LogError(
                        $"Water tile at {pos} is missing its WaterTileTracker.",
                        this);
                }
                else if (tracker.IsSourceTile)
                {
                    sourceWaterTiles.Add(pos);
                }
            }

            if (tile.tileState == TileData.TileState.FireTile ||
                tile.tileState == TileData.TileState.GrassTile ||
                tile.tileState == TileData.TileState.WaterTile)
            {
                specialTiles.Add(pos);
            }
        }

        // Calculate fire, water, and grass interactions
        // using the current board.
        foreach (Vector3Int pos in specialTiles)
        {
            Dictionary<Vector3Int, TileBase> changes =
                CheckAllNeighbors(pos, sourceWaterTiles);

            foreach (KeyValuePair<Vector3Int, TileBase> change in changes)
            {
                environmentChanges[change.Key] = change.Value;
            }
        }

        // Apply environmental changes BEFORE Game of Life.
        foreach (KeyValuePair<Vector3Int, TileBase> change
                 in environmentChanges)
        {
            map.SetTile(change.Key, change.Value);
            hasChanged = true;
            Tile tile = map.GetTile(change.Key) as Tile;
            //SpriteRenderer spriteRenderer = tile.sprite;


            TileData newTile = GetTileFromMap(change.Key);

            if (newTile != null &&
                newTile.tileState == TileData.TileState.GrassTile)
            {
                SetGrassTTL(change.Key, grassTTL);
            }

            if (newTile != null &&
                newTile.tileState == TileData.TileState.WaterTile)
            {
                GameObject tileObject =
                    map.GetInstantiatedObject(change.Key);
                WaterTileTracker tracker = tileObject != null
                    ? tileObject.GetComponent<WaterTileTracker>()
                    : null;

                if (tracker == null)
                {
                    Debug.LogError(
                        $"New water tile at {change.Key} is missing its WaterTileTracker.",
                        this);
                }
                else
                {
                    tracker.SetSourceTile(false);
                }
            }

            if (newTile != null &&
                newTile.tileState == TileData.TileState.FireTile)
            {
                GameObject tileObject =
                    map.GetInstantiatedObject(change.Key);

                if (tileObject != null)
                {
                    FireTileTracker tracker =
                        tileObject.GetComponent<FireTileTracker>();

                    if (tracker != null)
                        tracker.SetFireTTL(fireLife);
                }
            }
        }

        // PHASE 2: Conway's Game of Life with grass TTL.
        Dictionary<Vector3Int, TileBase> lifeChanges =
            new Dictionary<Vector3Int, TileBase>();

        // Track TTL updates separately so they are processed
        // before any tiles are replaced.
        List<Vector3Int> grassToAge = new List<Vector3Int>();
        List<Vector3Int> grassToDie = new List<Vector3Int>();
        List<Vector3Int> newGrass = new List<Vector3Int>();

        foreach (Vector3Int pos in bounds.allPositionsWithin)
        {
            TileData tile = GetTileFromMap(pos);

            if (tile == null ||
                tile.tileState == TileData.TileState.UITile)
                continue;

            int grassCount = CountGrassNeighbors(pos);

            switch (tile.tileState)
            {
                case TileData.TileState.NormalTile:
                case TileData.TileState.WallTile:
                    // Birth: exactly 3 grass neighbors.
                    if (grassCount == 3)
                    {
                        lifeChanges[pos] = allTiles[2];
                        newGrass.Add(pos);
                        SpawnParticles(grassParticles, pos);
                    }
                    break;

                case TileData.TileState.GrassTile:
                    // Survival: 2 or 3 neighbors.
                    // Otherwise, lose 1 TTL.
                    if (grassCount < 2 || grassCount > 3)
                    {
                        grassToAge.Add(pos);
                    }
                    break;
            }
        }

        // Age grass that failed the survival rules.
        foreach (Vector3Int pos in grassToAge)
        {
            GameObject tileObject = map.GetInstantiatedObject(pos);

            if (tileObject == null)
                continue;

            GrassLightTracker tracker =
                tileObject.GetComponent<GrassLightTracker>();

            if (tracker == null)
                continue;

            tracker.DecrementTTL();

            if (tracker.TTL <= 0)
            {
                lifeChanges[pos] = allTiles[0];
                grassToDie.Add(pos);
            }
        }

        // Apply all calculated Game of Life changes.
        foreach (KeyValuePair<Vector3Int, TileBase> change in lifeChanges)
        {
            map.SetTile(change.Key, change.Value);
            hasChanged = true;
        }

        // Initialize TTL for newly spawned grass.
        foreach (Vector3Int pos in newGrass)
        {
            SetGrassTTL(pos, grassTTL);
        }

        if (hasChanged)
        {
            LivesCounter.instance.PlayRandomClip("TileChange");
        }
    }



    Dictionary<Vector3Int, TileBase> CheckAllNeighbors(
        Vector3Int position,
        HashSet<Vector3Int> sourceWaterTiles)
    {

        Dictionary<Vector3Int, TileBase> changes = new Dictionary<Vector3Int, TileBase>();
        TileData currentTile = GetTileFromMap(position);
        if (currentTile == null)
            return changes;

        foreach (Vector3Int nextPos in GetNeighbors(position))
        {
            //chunky switch boi 
            TileData neighborTile = GetTileFromMap(nextPos);
            if (neighborTile == null)
                continue;
            switch ((currentTile.tileState, neighborTile.tileState))
            {
                case (TileData.TileState.FireTile, TileData.TileState.GrassTile):
                    changes[nextPos] = allTiles[1];
                    SpawnParticles(fireParticles, nextPos);
                    break;

                case (TileData.TileState.GrassTile, TileData.TileState.WaterTile):
                    changes[nextPos] = allTiles[2];
                    SpawnParticles(grassParticles, nextPos);
                    break;

                case (TileData.TileState.WaterTile, TileData.TileState.FireTile):
                    changes[nextPos] = allTiles[3];
                    SpawnParticles(waterParticles, nextPos);
                    break;
                case (TileData.TileState.WaterTile, TileData.TileState.NormalTile):
                    if (IsWithinSourceWaterRange(nextPos, sourceWaterTiles))
                    {
                        changes[nextPos] = allTiles[3];
                        SpawnParticles(waterParticles, nextPos);
                    }
                    break;

            }

        }

        return changes;
    }

    private bool IsWithinSourceWaterRange(
        Vector3Int position,
        HashSet<Vector3Int> sourceWaterTiles)
    {
        foreach (Vector3Int sourcePosition in sourceWaterTiles)
        {
            int xDistance = Mathf.Abs(position.x - sourcePosition.x);
            int yDistance = Mathf.Abs(position.y - sourcePosition.y);

            if (Mathf.Max(xDistance, yDistance) <= WaterSourceRange)
                return true;
        }

        return false;
    }



    List<Vector3Int> GetNeighbors(Vector3Int start)
    {
        List<Vector3Int> neighbors = new List<Vector3Int>();
        foreach (Vector3Int direction in gameOfLifeDirections)
        {
            neighbors.Add(start + direction);
        }
        return neighbors;
    }

    int CountGrassNeighbors(Vector3Int position)
    {
        int grassCount = 0;

        foreach (Vector3Int neighborPos in GetNeighbors(position))
        {
            TileData neighborTile = GetTileFromMap(neighborPos);

            if (neighborTile != null &&
                neighborTile.tileState == TileData.TileState.GrassTile)
            {
                grassCount++;
            }
        }

        return grassCount;
    }




    public void ResetLevel()
    {
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    public void SetTileColor(Vector3 position, Color color)
    {
        Vector3Int gridPos = map.WorldToCell(position);

        map.SetColor(gridPos, color);
    }

    public void SetPreviewTile(Vector3 position, Color color, TileBase currentTile)
    {
        Vector3Int cellPos = map.WorldToCell(position);

        previewMap.SetTile(cellPos, currentTile);
        previewMap.SetTileFlags(cellPos, TileFlags.None);
        previewMap.SetColor(cellPos, color);
    }

    public void ClearPreviewMap()
    {
        previewMap.ClearAllTiles();
    }

    void SpawnParticles(ParticleSystem particleSystem, Vector3 pos)
    {
        particlesInstance = Instantiate(particleSystem, pos, Quaternion.identity);
    }


    bool CheckMoveCounterTiles()
    {
        TileData onesTile = GetTileFromMap(moveOnesPlace);
        TileData tensTile = GetTileFromMap(movesTensPlace);

        if (onesTile == null || tensTile == null || onesTile.tileState != TileData.TileState.UITile || tensTile.tileState != TileData.TileState.UITile)
        {
            return false;
        }

        return true;
    }

    public void SynchMoveCounterTiles()
    {
        TileBase onesTile = TileAtPos(moveOnesPlace);
        TileBase tensTile = TileAtPos(movesTensPlace);

        int total = numberTiles.IndexOf(tensTile) * 10 + numberTiles.IndexOf(onesTile);
        moveCounter = total;
    }

    bool CheckLivesCounterTiles()
    {
        TileData onesTile = GetTileFromMap(livesOnesPlace);
        TileData tensTile = GetTileFromMap(livesTensPlace);

        if (onesTile == null || tensTile == null || onesTile.tileState != TileData.TileState.UITile || tensTile.tileState != TileData.TileState.UITile)
        {
            return false;
        }
        return true;
    }

    public void SynchLivesCounterTiles()
    {

        TileBase onesTile = TileAtPos(livesOnesPlace);
        TileBase tensTile = TileAtPos(livesTensPlace);

        int total = numberTiles.IndexOf(tensTile) * 10 + numberTiles.IndexOf(onesTile);
        LivesCounter.instance.SetLives(total);
    }
    public void SetLivesCounterTiles()
    {
        int ones = LivesCounter.instance.GetLives() % 10;
        int tens = (LivesCounter.instance.GetLives() / 10) % 10;
        map.SetTile(Vector3Int.FloorToInt(livesOnesPlace), numberTiles[ones]);
        map.SetTile(Vector3Int.FloorToInt(livesTensPlace), numberTiles[tens]);
    }

    private void SetGrassTTL(Vector3Int pos, int ttl)
    {
        GameObject tileObject = map.GetInstantiatedObject(pos);

        if (tileObject == null)
            return;

        GrassLightTracker tracker =
            tileObject.GetComponent<GrassLightTracker>();

        if (tracker != null)
            tracker.SetGrassTTL(ttl);
    }

    private IEnumerator LevelTransition(Vector3 pos, int index)
    {
        GameObject cam = Camera.main.gameObject;


        Transform camTransform = cam.transform;
        Animator animator = cam.GetComponent<Animator>();

        animator.SetTrigger("NewScene");

        camTransform.DOLocalMove(
            new Vector3(pos.x, pos.y, -10),
            0.2f
        ).SetLink(cam);

        float animationLength = animator.GetCurrentAnimatorStateInfo(0).length - 0.05f;

        yield return new WaitForSeconds(animationLength);


        SceneManager.LoadScene(index);
    }

    public void LoadLevel(Vector3 pos, int index)
    {

        if (instance == null && nextLevelCalled)
            return;
        nextLevelCalled = true;
        StartCoroutine(LevelTransition(pos, index));
    }
    private IEnumerator SpellLevelTitle()
    {
        Vector3Int startPosition = map.WorldToCell(topRowStart.position);

        for (int i = 0; i < levelTitle.Length; i++)
        {
            char character = char.ToUpper(levelTitle[i]);

            // Preserve empty spaces between words
            if (character == ' ')
                continue;

            // Convert A-Z to indices 0-25
            int index = character - 'A';

            // Skip invalid characters
            if (index < 0 || index >= letterTiles.Count)
                continue;

            // Place the letter tile
            Vector3Int position = startPosition + new Vector3Int(i, 0, 0);

            map.SetTile(position, letterTiles[index]);

            // Wait before spelling the next letter
            yield return new WaitForSeconds(typingSpeed);
        }

    }
}
