using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using System.Collections.Generic;

public class GomokuManager : MonoBehaviour
{
    [Header("Sprites & References")]
    public SpriteRenderer boardSpriteRenderer;
    public Sprite blackSprite;
    public Sprite whiteSprite;
    public TMP_Text statusText;

    [Header("Game Settings")]
    public int gridSize = 15;
    public float stoneZ = -0.1f;
    public float stonesScale = 1f;

    [Header("AI Settings")]
    public bool aiEnabled = true;
    public float aiDelay = 0.2f; // AI 下棋延遲（秒）

    private int[,] board;
    private bool blackTurn = true;  // 玩家 = 黑棋
    private float cellSize;
    private Vector2 boardOriginLocal;
    private Transform boardTransform;
    private System.Random rnd = new System.Random();

    void Start()
    {
        if (boardSpriteRenderer == null)
        {
            Debug.LogError("請在 Inspector 指定 boardSpriteRenderer (BG)。");
            enabled = false;
            return;
        }

        boardTransform = boardSpriteRenderer.transform;
        InitBoard();
        UpdateStatusText();
    }

    void InitBoard()
    {
        board = new int[gridSize, gridSize];

        Vector2 boardSize = boardSpriteRenderer.bounds.size;
        cellSize = Mathf.Min(boardSize.x, boardSize.y) / (gridSize - 1);

        Vector3 worldCenter = boardSpriteRenderer.bounds.center;
        Vector3 localCenter = boardTransform.InverseTransformPoint(worldCenter);
        Vector2 half = new Vector2(boardSize.x, boardSize.y) * 0.5f;
        boardOriginLocal = new Vector2(localCenter.x - half.x, localCenter.y - half.y);
    }

    void Update()
    {
        // 只有玩家輪到（黑棋）才接受輸入
        if (!blackTurn) return;

        // 檢查鼠標點擊（編輯器）
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            TryPlaceStoneAtScreenPosition(Mouse.current.position.ReadValue());

        // 檢查觸摸（行動裝置）
        if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame)
            TryPlaceStoneAtScreenPosition(Touchscreen.current.primaryTouch.position.ReadValue());
    }

    void TryPlaceStoneAtScreenPosition(Vector2 screenPosition)
    {
        if (!blackTurn) return; // 只有玩家能手動下

        Vector3 worldPos = Camera.main.ScreenToWorldPoint(new Vector3(screenPosition.x, screenPosition.y, 10f));
        Vector3 local = boardTransform.InverseTransformPoint(worldPos);

        float relX = local.x - boardOriginLocal.x;
        float relY = local.y - boardOriginLocal.y;

        int ix = Mathf.RoundToInt(relX / cellSize);
        int iy = Mathf.RoundToInt(relY / cellSize);

        PlayerPlace(ix, iy);
    }

    void PlayerPlace(int ix, int iy)
    {
        if (!InBounds(ix, iy)) return;
        if (board[ix, iy] != 0) return;

        PlaceStone(ix, iy, 1); // 黑棋 = 玩家

        if (CheckWin(ix, iy, 1))
        {
            if (statusText != null) statusText.text = "黑棋獲勝！";
            Debug.Log("黑棋獲勝！");
            enabled = false;
            return;
        }

        blackTurn = false;
        UpdateStatusText();

        // AI 下棋（若啟用）
        if (aiEnabled)
            Invoke(nameof(AI_Move), aiDelay);
        else
        {
            blackTurn = true; // 如果 AI 關掉就直接把回合還給玩家
            UpdateStatusText();
        }
    }

    // === AI Move ===
    void AI_Move()
    {
        // Safety: 若遊戲已結束、中途有人再按下就不要下
        if (!enabled) return;

        Vector2Int move = FindBestMoveByScore();

        // 萬一沒有找到（理論上不會），找第一個空格
        if (move.x < 0)
        {
            bool found = false;
            for (int x = 0; x < gridSize && !found; x++)
                for (int y = 0; y < gridSize && !found; y++)
                    if (board[x, y] == 0)
                    {
                        move = new Vector2Int(x, y);
                        found = true;
                    }
        }

        PlaceStone(move.x, move.y, 2); // 白棋 = AI

        if (CheckWin(move.x, move.y, 2))
        {
            if (statusText != null) statusText.text = "白棋獲勝！（AI）";
            Debug.Log("白棋（AI）獲勝！");
            enabled = false;
            return;
        }

        blackTurn = true;
        UpdateStatusText();
    }

    // 以評分搜尋最佳下一步（中等 AI）
    Vector2Int FindBestMoveByScore()
    {
        long bestScore = long.MinValue;
        List<Vector2Int> bestMoves = new List<Vector2Int>();

        for (int x = 0; x < gridSize; x++)
        {
            for (int y = 0; y < gridSize; y++)
            {
                if (board[x, y] != 0) continue;

                // 給予權重：AI（白）進攻得分 + 玩家（黑）威脅得分 * 防守權重
                long scoreAI = EvaluatePosition(x, y, 2);
                long scorePlayerThreat = EvaluatePosition(x, y, 1);
                long totalScore = scoreAI + scorePlayerThreat * 9; // 防守權重略高（9），可調整

                // 微量隨機，打破平手，使行為較不死板
                totalScore += rnd.Next(0, 30);

                if (totalScore > bestScore)
                {
                    bestScore = totalScore;
                    bestMoves.Clear();
                    bestMoves.Add(new Vector2Int(x, y));
                }
                else if (totalScore == bestScore)
                {
                    bestMoves.Add(new Vector2Int(x, y));
                }
            }
        }

        if (bestMoves.Count == 0) return new Vector2Int(-1, -1);
        return bestMoves[rnd.Next(0, bestMoves.Count)];
    }

    // 評估一格對指定 player 的價值（Sum of 4 directions）
    long EvaluatePosition(int x, int y, int player)
    {
        long score = 0;
        // 4 個方向：橫、直、斜1、斜2
        score += EvaluateDirection(x, y, 1, 0, player);
        score += EvaluateDirection(x, y, 0, 1, player);
        score += EvaluateDirection(x, y, 1, 1, player);
        score += EvaluateDirection(x, y, 1, -1, player);
        return score;
    }

    // 評估某方向的得分。邏輯：計算該方向連續同色棋的數量與兩邊是否被封鎖（邊界或對方棋）
    long EvaluateDirection(int x, int y, int dx, int dy, int player)
    {
        int count = 1; // 包含假設落在 (x,y)
        int blocks = 0; // 被阻塞的端點數 (0..2)

        // 正向搜尋
        int tx = x + dx;
        int ty = y + dy;
        while (InBounds(tx, ty) && board[tx, ty] == player)
        {
            count++;
            tx += dx; ty += dy;
        }
        if (!InBounds(tx, ty) || (InBounds(tx, ty) && board[tx, ty] != 0 && board[tx, ty] != player))
            blocks++;

        // 反向搜尋
        tx = x - dx;
        ty = y - dy;
        while (InBounds(tx, ty) && board[tx, ty] == player)
        {
            count++;
            tx -= dx; ty -= dy;
        }
        if (!InBounds(tx, ty) || (InBounds(tx, ty) && board[tx, ty] != 0 && board[tx, ty] != player))
            blocks++;

        // 根據 count 與 blocks 給分（分數為 long，較大的情況為更強的威脅）
        // 規則參考：五子、活四、死四、活三、死三、活二、死二...
        if (count >= 5)
            return 100000000L; // 立刻致勝
        if (count == 4)
        {
            if (blocks == 0)      // 活四
                return 10000000L;
            if (blocks == 1)      // 死四（被封一端）
                return 1000000L;
            return 10000L;
        }
        if (count == 3)
        {
            if (blocks == 0)      // 活三
                return 500000L;
            if (blocks == 1)      // 死三
                return 50000L;
            return 500L;
        }
        if (count == 2)
        {
            if (blocks == 0)      // 活二
                return 10000L;
            if (blocks == 1)      // 死二
                return 1000L;
            return 100L;
        }
        if (count == 1)
        {
            if (blocks == 0)
                return 50L;        // 單子且兩邊都空
            if (blocks == 1)
                return 10L;
            return 1L;
        }

        return 0L;
    }

    // ================================
    //       放棋 & 判定 (原本的)
    // ================================
    void PlaceStone(int ix, int iy, int player)
    {
        if (!InBounds(ix, iy)) return;
        board[ix, iy] = player;

        Vector3 stoneLocalPos = new Vector3(boardOriginLocal.x + ix * cellSize, boardOriginLocal.y + iy * cellSize, 0f);
        Vector3 stoneWorldPos = boardTransform.TransformPoint(stoneLocalPos);
        GameObject stone = new GameObject($"Stone_{ix}_{iy}");
        stone.transform.position = new Vector3(stoneWorldPos.x, stoneWorldPos.y, stoneZ);
        SpriteRenderer sr = stone.AddComponent<SpriteRenderer>();
        sr.sprite = (player == 1) ? blackSprite : whiteSprite;
        sr.sortingOrder = 1;
        stone.transform.localScale = Vector3.one * stonesScale;
    }

    void UpdateStatusText()
    {
        if (statusText != null)
        {
            if (!enabled)
            {
                statusText.text = "遊戲結束";
                return;
            }
            statusText.text = blackTurn ? "輪到：黑棋（玩家）" : (aiEnabled ? "AI 思考中..." : "輪到：白棋（AI 已關）");
        }
    }

    bool CheckWin(int x, int y, int player)
    {
        if (CountLine(x, y, 1, 0, player) >= 5) return true;
        if (CountLine(x, y, 0, 1, player) >= 5) return true;
        if (CountLine(x, y, 1, 1, player) >= 5) return true;
        if (CountLine(x, y, 1, -1, player) >= 5) return true;
        return false;
    }

    int CountLine(int x, int y, int dx, int dy, int player)
    {
        int count = 1;
        int ix = x + dx, iy = y + dy;
        while (InBounds(ix, iy) && board[ix, iy] == player)
        {
            count++; ix += dx; iy += dy;
        }
        ix = x - dx; iy = y - dy;
        while (InBounds(ix, iy) && board[ix, iy] == player)
        {
            count++; ix -= dx; iy -= dy;
        }
        return count;
    }

    bool InBounds(int x, int y)
    {
        return x >= 0 && x < gridSize && y >= 0 && y < gridSize;
    }

    public void RestartGame()
    {
        var allRenderers = FindObjectsOfType<SpriteRenderer>();
        foreach (var r in allRenderers)
        {
            if (r.gameObject.name.StartsWith("Stone_") && r.transform.parent == null)
                Destroy(r.gameObject);
        }

        board = new int[gridSize, gridSize];
        blackTurn = true;
        enabled = true;
        UpdateStatusText();

        Debug.Log("遊戲已重新開始");
    }
}
