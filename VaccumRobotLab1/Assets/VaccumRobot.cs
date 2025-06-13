using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class VacuumRobot : MonoBehaviour
{
    [Header("Movement Settings")]
    public float moveSpeed = 2f;
    public float rotationSpeed = 180f;
    public float detectionDistance = 1f;

    [Header("Speed Slider Settings")]
    public bool showSpeedSlider = true;
    public float minSpeed = 0.5f;
    public float maxSpeed = 10f;
    public Vector2 sliderPosition = new Vector2(10, 10);
    public Vector2 sliderSize = new Vector2(200, 20);
    public bool showSpeedValue = true;

    [Header("UI Style Settings")]
    public Color sliderBackgroundColor = Color.gray;
    public Color sliderForegroundColor = Color.green;
    public Color textColor = Color.white;
    public int fontSize = 12;

    [Header("Room Coverage")]
    public float roomWidth = 10f;
    public float roomLength = 10f;
    public float coverageGridSize = 0.5f;

    [Header("Obstacle Detection")]
    public LayerMask obstacleLayer = -1;
    public float raycastLength = 1.5f;

    [Header("Room Detection")]
    public bool usePhysicsForBounds = true;
    public bool enableRoomBounds = false;

    [Header("Cleaning Pattern")]
    public CleaningPattern cleaningPattern = CleaningPattern.Random;

    [Header("Rotation Settings")]
    public bool alwaysTurnRight = false;
    public bool randomTurnDirection = false;
    public bool showDebugRays = true;
    public bool showCoverageMap = true;

    // Private variables
    private Rigidbody2D rb;
    private Vector3 currentDirection;
    private float changeDirectionTimer;
    private float changeDirectionInterval = 3f;

    // Coverage tracking
    private HashSet<Vector2Int> visitedCells = new HashSet<Vector2Int>();
    private Vector2Int currentCell;
    private Vector3 roomCenter;

    // Spiral pattern variables
    private Queue<Vector3> spiralPath = new Queue<Vector3>();
    private Vector3 targetPosition;
    private bool followingPath = false;

    // Random movement variables
    private float stuckTimer = 0f;
    private float maxStuckTime = 2f;
    private Vector3 lastPosition;

    // GUI Style variables
    private GUIStyle sliderStyle;
    private GUIStyle thumbStyle;
    private GUIStyle labelStyle;
    private GUIStyle boxStyle;
    private bool stylesInitialized = false;

    public enum CleaningPattern
    {
        Random,
        Spiral,
        ZigZag,
        BorderFirst
    }

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        if (rb == null)
        {
            rb = gameObject.AddComponent<Rigidbody2D>();
        }

        rb.freezeRotation = true;
        rb.linearDamping = 5f;
        rb.gravityScale = 0f;
    }

    void Start()
    {
        currentDirection = GetRandomDirection2D();
        roomCenter = transform.position;
        lastPosition = transform.position;

        GenerateCleaningPath();
        StartCoroutine(TrackCoverage());

        Debug.Log("🤖 Vacuum Robot Started!");
        Debug.Log("📊 Sử dụng thanh trượt để điều chỉnh tốc độ");
    }

    void InitializeGUIStyles()
    {
        if (stylesInitialized) return;

        // Box style cho background
        boxStyle = new GUIStyle(GUI.skin.box);
        boxStyle.normal.background = MakeTexture(2, 2, new Color(0, 0, 0, 0.7f));

        // Label style
        labelStyle = new GUIStyle(GUI.skin.label);
        labelStyle.normal.textColor = textColor;
        labelStyle.fontSize = fontSize;
        labelStyle.fontStyle = FontStyle.Bold;

        // Slider style
        sliderStyle = new GUIStyle(GUI.skin.horizontalSlider);
        sliderStyle.normal.background = MakeTexture(2, 2, sliderBackgroundColor);
        sliderStyle.fixedHeight = sliderSize.y;

        // Thumb style
        thumbStyle = new GUIStyle(GUI.skin.horizontalSliderThumb);
        thumbStyle.normal.background = MakeTexture(2, 2, sliderForegroundColor);
        thumbStyle.fixedWidth = 20;
        thumbStyle.fixedHeight = sliderSize.y + 4;

        stylesInitialized = true;
    }

    Texture2D MakeTexture(int width, int height, Color color)
    {
        Color[] pix = new Color[width * height];
        for (int i = 0; i < pix.Length; i++)
            pix[i] = color;

        Texture2D result = new Texture2D(width, height);
        result.SetPixels(pix);
        result.Apply();
        return result;
    }

    void Update()
    {
        if (rb == null || currentDirection == Vector3.zero) return;

        Move();
        CheckForObstacles2D();
        TrackCurrentCell2D();
        CheckIfStuck();

        if (cleaningPattern == CleaningPattern.Random)
        {
            changeDirectionTimer += Time.deltaTime;
            if (changeDirectionTimer >= changeDirectionInterval)
            {
                ChangeDirection2D();
                changeDirectionTimer = 0f;
            }
        }
    }

    void OnGUI()
    {
        if (!showSpeedSlider) return;

        InitializeGUIStyles();

        // Tính toán kích thước panel
        float panelWidth = sliderSize.x + 20;
        float panelHeight = showSpeedValue ? 80 : 50;

        // Vẽ background panel
        GUI.Box(new Rect(sliderPosition.x - 10, sliderPosition.y - 10, panelWidth, panelHeight), "", boxStyle);

        // Title
        GUI.Label(new Rect(sliderPosition.x, sliderPosition.y, sliderSize.x, 20),
                  "🚀 Tốc độ Robot", labelStyle);

        // Speed Slider
        float newSpeed = GUI.HorizontalSlider(
            new Rect(sliderPosition.x, sliderPosition.y + 25, sliderSize.x, sliderSize.y),
            moveSpeed, minSpeed, maxSpeed, sliderStyle, thumbStyle);

        // Cập nhật tốc độ nếu có thay đổi
        if (Mathf.Abs(newSpeed - moveSpeed) > 0.01f)
        {
            SetSpeed(newSpeed);
        }

        // Hiển thị giá trị tốc độ
        if (showSpeedValue)
        {
            string speedText = $"Tốc độ: {moveSpeed:F1} units/s";
            GUI.Label(new Rect(sliderPosition.x, sliderPosition.y + 50, sliderSize.x, 20),
                      speedText, labelStyle);
        }

        // Thêm thông tin bổ sung
        //DrawAdditionalInfo();
    }

    void DrawAdditionalInfo()
    {
        // Panel thông tin bổ sung
        float infoY = sliderPosition.y + 100;
        float infoWidth = sliderSize.x + 20;
        float infoHeight = 60; // Giảm chiều cao do bỏ speed preset buttons

        GUI.Box(new Rect(sliderPosition.x - 10, infoY, infoWidth, infoHeight), "", boxStyle);

        // Coverage info
        //float coverage = GetCoveragePercentage();
        //GUI.Label(new Rect(sliderPosition.x, infoY + 5, sliderSize.x, 20),
        //          $"📊 Độ phủ: {coverage:F1}%", labelStyle);

        // Pattern info
        //GUI.Label(new Rect(sliderPosition.x, infoY + 25, sliderSize.x, 20),
        //          $"🔄 Pattern: {cleaningPattern}", labelStyle);
    }

    public void SetSpeed(float newSpeed)
    {
        float oldSpeed = moveSpeed;
        moveSpeed = Mathf.Clamp(newSpeed, minSpeed, maxSpeed);

        if (Mathf.Abs(oldSpeed - moveSpeed) > 0.01f)
        {
            Debug.Log($"🚀 Tốc độ robot thay đổi: {moveSpeed:F1} units/s");
        }
    }

    // Movement methods
    void Move()
    {
        switch (cleaningPattern)
        {
            case CleaningPattern.Random:
                MoveRandom();
                break;
            case CleaningPattern.Spiral:
                MoveSpiral();
                break;
            case CleaningPattern.ZigZag:
                MoveZigZag();
                break;
            case CleaningPattern.BorderFirst:
                MoveBorderFirst();
                break;
        }
    }

    void MoveRandom()
    {
        rb.linearVelocity = new Vector2(currentDirection.x, currentDirection.y) * moveSpeed;
    }

    void MoveSpiral()
    {
        if (spiralPath.Count > 0 && !followingPath)
        {
            targetPosition = spiralPath.Dequeue();
            followingPath = true;
        }

        if (followingPath)
        {
            Vector3 direction = (targetPosition - transform.position).normalized;
            rb.linearVelocity = new Vector2(direction.x, direction.y) * moveSpeed;

            if (Vector3.Distance(transform.position, targetPosition) < 0.3f)
            {
                followingPath = false;
            }
        }
        else
        {
            rb.linearVelocity = Vector2.zero;
            if (spiralPath.Count == 0)
            {
                cleaningPattern = CleaningPattern.Random;
                currentDirection = GetRandomDirection2D();
            }
        }
    }

    void MoveZigZag()
    {
        rb.linearVelocity = new Vector2(currentDirection.x, currentDirection.y) * moveSpeed;
    }

    void MoveBorderFirst()
    {
        rb.linearVelocity = new Vector2(currentDirection.x, currentDirection.y) * moveSpeed;
    }

    void CheckForObstacles2D()
    {
        Vector2[] rayDirections = {
            currentDirection.normalized,
            (currentDirection + Vector3.right * 0.5f).normalized,
            (currentDirection - Vector3.right * 0.5f).normalized,
            Vector2.right,
            Vector2.left,
            Vector2.up,
            Vector2.down
        };

        bool obstacleDetected = false;

        foreach (Vector2 direction in rayDirections)
        {
            RaycastHit2D hit = Physics2D.Raycast(transform.position, direction, raycastLength, obstacleLayer);

            if (showDebugRays)
            {
                Debug.DrawRay(transform.position, direction * raycastLength, Color.red);
            }

            if (hit.collider != null && hit.collider.gameObject != gameObject)
            {
                obstacleDetected = true;
                break;
            }
        }

        if (enableRoomBounds)
        {
            Vector3 pos = transform.position;
            if (pos.x <= roomCenter.x - roomWidth / 2 + 0.5f ||
                pos.x >= roomCenter.x + roomWidth / 2 - 0.5f ||
                pos.y <= roomCenter.y - roomLength / 2 + 0.5f ||
                pos.y >= roomCenter.y + roomLength / 2 - 0.5f)
            {
                obstacleDetected = true;
            }
        }

        if (obstacleDetected)
        {
            AvoidObstacle2D();
        }
    }

    void AvoidObstacle2D()
    {
        rb.linearVelocity = Vector2.zero;

        float rotationAngle = 90f;

        if (randomTurnDirection)
        {
            if (Random.value > 0.5f) rotationAngle = -90f;
        }
        else
        {
            if (!alwaysTurnRight) rotationAngle = -90f;
        }

        float currentAngle = Mathf.Atan2(currentDirection.y, currentDirection.x) * Mathf.Rad2Deg;
        float newAngle = currentAngle + rotationAngle;
        currentDirection = new Vector3(
            Mathf.Cos(newAngle * Mathf.Deg2Rad),
            Mathf.Sin(newAngle * Mathf.Deg2Rad),
            0
        ).normalized;

        transform.rotation = Quaternion.AngleAxis(newAngle, Vector3.forward);

        changeDirectionTimer = 0f;
        stuckTimer = 0f;
    }

    void ChangeDirection2D()
    {
        currentDirection = GetRandomDirection2D();

        if (currentDirection != Vector3.zero)
        {
            float angle = Mathf.Atan2(currentDirection.y, currentDirection.x) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.AngleAxis(angle, Vector3.forward);
        }
    }

    Vector3 GetRandomDirection2D()
    {
        float angle = Random.Range(0f, 360f);
        return new Vector3(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad), 0).normalized;
    }

    void GenerateCleaningPath()
    {
        switch (cleaningPattern)
        {
            case CleaningPattern.Spiral:
                GenerateSpiralPath();
                break;
            case CleaningPattern.ZigZag:
                GenerateZigZagPath();
                break;
            case CleaningPattern.BorderFirst:
                GenerateBorderFirstPath();
                break;
        }
    }

    void GenerateSpiralPath()
    {
        spiralPath.Clear();
        Vector3 center = roomCenter;
        float radius = 0.5f;
        float maxRadius = Mathf.Min(roomWidth, roomLength) / 2 - 1f;

        while (radius < maxRadius)
        {
            for (float angle = 0; angle < 360; angle += 20f)
            {
                float x = center.x + radius * Mathf.Cos(angle * Mathf.Deg2Rad);
                float y = center.y + radius * Mathf.Sin(angle * Mathf.Deg2Rad);
                spiralPath.Enqueue(new Vector3(x, y, center.z));
            }
            radius += 0.8f;
        }
    }

    void GenerateZigZagPath()
    {
        // Implement zigzag path generation
    }

    void GenerateBorderFirstPath()
    {
        // Implement border-first path generation
    }

    void TrackCurrentCell2D()
    {
        Vector2Int newCell = new Vector2Int(
            Mathf.FloorToInt(transform.position.x / coverageGridSize),
            Mathf.FloorToInt(transform.position.y / coverageGridSize)
        );

        if (newCell != currentCell)
        {
            currentCell = newCell;
            visitedCells.Add(currentCell);
        }
    }

    void CheckIfStuck()
    {
        if (Vector3.Distance(transform.position, lastPosition) < 0.1f)
        {
            stuckTimer += Time.deltaTime;
            if (stuckTimer >= maxStuckTime)
            {
                float rotationAngle = 90f;

                if (randomTurnDirection)
                {
                    if (Random.value > 0.5f) rotationAngle = -90f;
                }
                else
                {
                    if (!alwaysTurnRight) rotationAngle = -90f;
                }

                float currentAngle = Mathf.Atan2(currentDirection.y, currentDirection.x) * Mathf.Rad2Deg;
                float newAngle = currentAngle + rotationAngle;

                currentDirection = new Vector3(
                    Mathf.Cos(newAngle * Mathf.Deg2Rad),
                    Mathf.Sin(newAngle * Mathf.Deg2Rad),
                    0
                ).normalized;

                transform.rotation = Quaternion.AngleAxis(newAngle, Vector3.forward);
                rb.linearVelocity = new Vector2(currentDirection.x, currentDirection.y) * moveSpeed * 1.5f;
                stuckTimer = 0f;
            }
        }
        else
        {
            stuckTimer = 0f;
            lastPosition = transform.position;
        }
    }

    IEnumerator TrackCoverage()
    {
        while (true)
        {
            yield return new WaitForSeconds(1f);

            float totalCells = (roomWidth / coverageGridSize) * (roomLength / coverageGridSize);
            float coveragePercentage = (visitedCells.Count / totalCells) * 100f;

            if (coveragePercentage >= 95f)
            {
                Debug.Log("✅ Đã hoàn thành việc quét phòng!");
            }
        }
    }

    // Public methods
    public void SetCleaningPattern(CleaningPattern pattern)
    {
        cleaningPattern = pattern;
        GenerateCleaningPath();
    }

    public void ResetCoverage()
    {
        visitedCells.Clear();
    }

    public float GetCoveragePercentage()
    {
        float totalCells = (roomWidth / coverageGridSize) * (roomLength / coverageGridSize);
        return (visitedCells.Count / totalCells) * 100f;
    }

    void OnDrawGizmos()
    {
        if (!showCoverageMap) return;

        Gizmos.color = Color.blue;
        Vector3 center = Application.isPlaying ? roomCenter : transform.position;
        Gizmos.DrawWireCube(center, new Vector3(roomWidth, roomLength, 0.1f));

        if (Application.isPlaying)
        {
            Gizmos.color = Color.green;
            foreach (Vector2Int cell in visitedCells)
            {
                Vector3 cellPos = new Vector3(
                    cell.x * coverageGridSize + coverageGridSize / 2,
                    cell.y * coverageGridSize + coverageGridSize / 2,
                    center.z + 0.05f
                );
                Gizmos.DrawCube(cellPos, Vector3.one * coverageGridSize * 0.8f);
            }
        }

        if (spiralPath.Count > 0)
        {
            Gizmos.color = Color.yellow;
            Vector3[] pathArray = spiralPath.ToArray();
            for (int i = 0; i < pathArray.Length - 1; i++)
            {
                Gizmos.DrawLine(pathArray[i], pathArray[i + 1]);
            }
        }
    }
}