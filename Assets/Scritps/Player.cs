using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Tilemaps;
using UnityEngine.SceneManagement;
using DG.Tweening;

public class Player : MonoBehaviour
{
    public static Player instance;
    [SerializeField] private float speed = 5.0f;
    public Vector3 moveTargetPos;
    public Vector3 pickUpPos;
    public GameObject pauseMenu;
    Rigidbody2D rb;
    TileBase currentTile;
    SpriteRenderer spriteRenderer;
    bool paused = false;
    bool checkedTile = false;
    bool dead = false;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        instance = this;
        rb = GetComponent<Rigidbody2D>();
        moveTargetPos = transform.position;
        pickUpPos = gameObject.transform.position + Vector3.right;
        spriteRenderer = GetComponent<SpriteRenderer>();
    }

    // Update is called once per frame
    void FixedUpdate()
    {
        if(dead)
            return;
        float alpha = Mathf.Lerp(0.5f, 1.0f, (Mathf.Sin(Time.time * 2.0f) + 1.0f) / 2.0f);


        if (currentTile == null && GameManager.instance.GetTileFromMap(pickUpPos) != null)
        {
            Color color = new Color(0.25f, 0.25f, 0.25f, alpha);
            GameManager.instance.SetPreviewTile(pickUpPos, color, GameManager.instance.GetTileBase(6));
        }
        else if (currentTile != null && GameManager.instance.GetTileFromMap(pickUpPos) == null)
        {
            Color color = new Color(0.75f, 0.75f, 0.75f, alpha);
            GameManager.instance.SetPreviewTile(pickUpPos, color, currentTile);
        }


        rb.MovePosition(Vector3.MoveTowards(rb.position, moveTargetPos, speed * Time.fixedDeltaTime));


        if (!checkedTile && Vector3.Distance(rb.position, moveTargetPos) < 0.01f)
        {
            checkedTile = true;
            rb.position = moveTargetPos;
            TileData currentTile = GameManager.instance.GetTileFromMap(gameObject.transform.position);
            if (currentTile == null)
            {
                PlayerDie();
                return;
            }
            GameManager.instance.TileChoices(currentTile, gameObject);
        }
    }

    public void Move(InputAction.CallbackContext context)
    {
        GameManager.instance.ClearPreviewMap();
        if (context.performed)
        {
            if (GameManager.instance.currentGameState != GameManager.GameState.PlayerTurn)
                return;
            Vector3 oldTargetPosition = moveTargetPos;
            Vector2 input = context.ReadValue<Vector2>();
            GameManager.instance.SetTileColor(pickUpPos, new Color(1.0f, 1.0f, 1.0f, 1.0f));

            if (Mathf.Abs(input.x) == 1.0f)
            {
                spriteRenderer.flipX = input.x > 0;
                moveTargetPos = transform.position + new Vector3(input.x, 0.0f, 0.0f);
                pickUpPos = moveTargetPos + new Vector3(input.x, 0.0f, 0.0f);
                TileData futureTile = GameManager.instance.GetTileFromMap(moveTargetPos);
                if (futureTile == null || futureTile.tileState == TileData.TileState.WallTile)
                {
                    moveTargetPos = oldTargetPosition;
                    pickUpPos = moveTargetPos + new Vector3(input.x, 0.0f, 0.0f);
                    return;
                }
            }
            else if (Mathf.Abs(input.y) == 1.0f)
            {
                moveTargetPos = transform.position + new Vector3(0f, input.y, 0f);
                pickUpPos = moveTargetPos + new Vector3(0f, input.y, 0f);
                TileData futureTile = GameManager.instance.GetTileFromMap(moveTargetPos);
                if (futureTile == null || futureTile.tileState == TileData.TileState.WallTile)
                {
                    moveTargetPos = oldTargetPosition;
                    pickUpPos = moveTargetPos + new Vector3(0f, input.y, 0f);
                    return;
                }
            }
            checkedTile = false;
            LivesCounter.instance.PlayRandomClip("PlayerMove");
            GameManager.instance.ChangeGameState(GameManager.GameState.LevelTurn);
        }
    }

    public void PickupTile(InputAction.CallbackContext context)
    {
        if (context.performed)
        {
            TileData tile = GameManager.instance.GetTileFromMap(pickUpPos);
            if (currentTile == null)
            {
                if (tile == null) return;
                switch (tile.tileState)
                {
                    case TileData.TileState.NormalTile:
                        currentTile = GameManager.instance.GetTileBase(0);
                        break;
                    case TileData.TileState.FireTile:
                        currentTile = GameManager.instance.GetTileBase(1);
                        break;
                    case TileData.TileState.GrassTile:
                        currentTile = GameManager.instance.GetTileBase(2);
                        break;
                    case TileData.TileState.WaterTile:
                        currentTile = GameManager.instance.GetTileBase(3);
                        break;
                    case TileData.TileState.UITile:
                        currentTile = GameManager.instance.TileAtPos(pickUpPos);
                        break;
                    default:
                        return;
                }
                LivesCounter.instance.PlayRandomClip("TilePickup");
                GameManager.instance.map.SetTile(Vector3Int.FloorToInt(pickUpPos), null);
            }
            else
            {
                if (tile == null)
                {
                    LivesCounter.instance.PlayRandomClip("TileDrop");
                    GameManager.instance.map.SetTile(Vector3Int.FloorToInt(pickUpPos), currentTile);
                    currentTile = null;
                }
            }
        }
    }

    public void SkipTurn(InputAction.CallbackContext context)
    {
        if (context.performed)
        {
            checkedTile = false;
            LivesCounter.instance.PlayRandomClip("PlayerMove");
            GameManager.instance.ChangeGameState(GameManager.GameState.LevelTurn);
        }
    }
    public void Pause(InputAction.CallbackContext context)
    {
        if (context.performed)
        {
            PlayButtonClick();
            paused = !paused;
            pauseMenu.SetActive(paused);
            LivesCounter.instance.SetCurrentLevelIndex(SceneManager.GetActiveScene().buildIndex);

        }
    }
    public void ResumeGame()
    {
        PlayButtonClick();
        paused = false;
        pauseMenu.SetActive(paused);
    }
    public void MainMenu()
    {
        PlayButtonClick();
        LivesCounter.instance.SaveProgress();
        GameManager.instance.LoadLevel(transform.position, 0);
    }
    public void QuitGame()
    {
        PlayButtonClick();
        LivesCounter.instance.SaveProgress();
        Application.Quit();
    }


    public void PlayerDie()
    {

        dead = true;
        LivesCounter.instance.PlayRandomClip("PlayerDie");
        Sequence sq = TweenHelper.DieEffect(transform, spriteRenderer);
        sq.OnComplete(() =>
        {
            GameManager.instance.ResetLevel();
            LivesCounter.instance.SubLives();
        });
    }

    public void PlayButtonHover()
    {
        LivesCounter.instance.PlayRandomClip("HighlightButton");
    }

    public void PlayButtonClick()
    {
        LivesCounter.instance.PlayRandomClip("ClickButton");
    }

}
