using UnityEngine;
using UnityEngine.EventSystems;
using System.Collections;

public class Block : MonoBehaviour
{
    // ========== Настройки ввода ==========
    public enum InputMode { Mouse, Touch }
    [SerializeField] private InputMode inputMode = InputMode.Mouse;

    // ========== Существующие поля ==========
    public const int Size = 5;
    public GameObject figureObject;
    [SerializeField] private Board board;
    [SerializeField] private Blocks blocks;
    [SerializeField] private Cell cellPrefab;
    [SerializeField] private BoxCollider2D boxCollider;
    private int polyominoIndex;
    private int colorIndex;
    private readonly Cell[,] cells = new Cell[Size, Size];

    private Vector3 position;
    private Vector3 scale;
    private Vector2 offset;
    private Vector3 previousMousePosition = Vector3.positiveInfinity;
    private Vector2Int previousDragPoint;
    private Vector2Int currentDragPoint;
    private Camera mainCamera;
    private Vector2 center;

    private bool hasBeenPositioned = false;

    [SerializeField] private float dragOffsetDistance = 3f;
    [SerializeField] private Vector2 dragOffsetDirection = new Vector2(-0.5f, 0.5f);
    [SerializeField] private float colliderScaleFactor = 1f;

    private int currentPolyominoIndex;

    [SerializeField] private GameObject Finger;  // Объект-подсказка (палец)

    // ========== Для сенсорного управления ==========
    private int activeTouchId = -1;
    private bool isDragging = false;
    private Vector2 dragStartScreenPos;
    private bool dragStarted = false;
    private float dragThreshold = 10f; // пикселей
    private Coroutine cancelDelayCoroutine;
    private float touchCancelDelay = 0.1f; // 50 мс

    private void Awake()
    {
        mainCamera = Camera.main;
        if (boxCollider == null)
            boxCollider = gameObject.AddComponent<BoxCollider2D>();
    }

    public void Initialize()
    {
        for (var r = 0; r < Size; ++r)
        {
            for (var c = 0; c < Size; ++c)
            {
                cells[r, c] = Instantiate(cellPrefab, transform);
            }
        }
    }

    public void UpdatePositionData()
    {
        position = transform.localPosition;
        scale = transform.localScale;
        hasBeenPositioned = true;
    }

    public Vector2Int GetBounds()
    {
        var polyomino = Polyominus.Get(polyominoIndex);
        var rows = polyomino.GetLength(0);
        var cols = polyomino.GetLength(1);

        int minX = cols, maxX = 0, minY = rows, maxY = 0;

        for (var r = 0; r < rows; ++r)
        {
            for (var c = 0; c < cols; ++c)
            {
                if (polyomino[r, c] > 0)
                {
                    if (c < minX) minX = c;
                    if (c > maxX) maxX = c;
                    if (r < minY) minY = r;
                    if (r > maxY) maxY = r;
                }
            }
        }

        return new Vector2Int(maxX - minX + 1, maxY - minY + 1);
    }

    public void Show(int polyominoIndex)
    {
        this.polyominoIndex = polyominoIndex;
        this.currentPolyominoIndex = polyominoIndex;
        colorIndex = Random.Range(0, 6);
        Hide();
        hasBeenPositioned = false;

        var polyomino = Polyominus.Get(polyominoIndex);
        var polyominoRows = polyomino.GetLength(0);
        var polyominoColumns = polyomino.GetLength(1);

        float sumX = 0, sumY = 0;
        int count = 0;
        for (var r = 0; r < polyominoRows; ++r)
        {
            for (var c = 0; c < polyominoColumns; ++c)
            {
                if (polyomino[r, c] > 0)
                {
                    sumX += c;
                    sumY += r;
                    ++count;
                }
            }
        }
        center = new Vector2(sumX / count, sumY / count);

        for (var r = 0; r < polyominoRows; ++r)
        {
            for (var c = 0; c < polyominoColumns; ++c)
            {
                if (polyomino[r, c] > 0)
                {
                    cells[r, c].transform.localPosition = new Vector3(
                        c - center.x,
                        r - center.y,
                        0
                    );
                    cells[r, c].SetColor(colorIndex);
                    cells[r, c].Normal();
                }
            }
        }

        UpdateCollider();
    }

    private void Hide()
    {
        for (var r = 0; r < Size; ++r)
        {
            for (var c = 0; c < Size; ++c)
            {
                cells[r, c].Hide();
            }
        }
    }

    public Vector2 GetColliderSize()
    {
        return boxCollider.size;
    }

    // ========== Универсальный метод начала захвата ==========
    private void StartDrag(Vector2 screenPosition)
    {
        SetChildSortingOrder(9);

        dragStartScreenPos = screenPosition;
        dragStarted = false;

        // Не вычисляем offset и не двигаем фигуру до тех пор, пока палец не сдвинется на порог
        if (Finger != null) Finger.SetActive(false);
    }

    private void OffsetFigureForDrag(Vector2 screenPosition)
    {
        Vector3 worldPos = mainCamera.ScreenToWorldPoint(screenPosition);
        worldPos.z = 0;

        Vector3 offsetPosition = worldPos + new Vector3(
            dragOffsetDirection.x * dragOffsetDistance,
            dragOffsetDirection.y * dragOffsetDistance,
            0
        );

        transform.position = offsetPosition;
        offset = (Vector2)transform.position - (Vector2)worldPos;
    }

    private void UpdateDrag(Vector2 screenPosition)
    {
        if (!dragStarted)
        {
            if (Vector2.Distance(screenPosition, dragStartScreenPos) < dragThreshold)
                return; // ещё не начали реально двигать

            dragStarted = true;
            // Инициализируем позицию только при реальном старте перетаскивания
            Vector3 mouseWorldPos = mainCamera.ScreenToWorldPoint(screenPosition);
            offset = (Vector2)transform.position - (Vector2)mouseWorldPos;
            transform.localScale = Vector3.one;
            OffsetFigureForDrag(screenPosition);
            UpdateDragPoint();
            board.Hover(currentDragPoint, polyominoIndex, colorIndex);
            previousDragPoint = currentDragPoint;
            return;
        }

        // Обычное обновление
        Vector3 worldPos = mainCamera.ScreenToWorldPoint(screenPosition);
        transform.position = (Vector3)((Vector2)worldPos + offset);
        UpdateDragPoint();

        if (currentDragPoint != previousDragPoint)
        {
            previousDragPoint = currentDragPoint;
            board.Hover(currentDragPoint, polyominoIndex, colorIndex);
        }
    }

    private void EndDrag()
    {
        SetChildSortingOrder(8);
        previousMousePosition = Vector3.positiveInfinity;

        if (!dragStarted)
        {
            // Не было перемещения – отмена, возвращаем на исходную позицию
            ResetToOriginalPosition();
            isDragging = false;
            activeTouchId = -1;
            dragStarted = false;
            return;
        }

        UpdateDragPoint();
        if (board.Place(currentDragPoint, polyominoIndex, colorIndex))
        {
            gameObject.SetActive(false);
            blocks.Remove();
        }
        else
        {
            ResetToOriginalPosition();
        }
        isDragging = false;
        activeTouchId = -1;
        dragStarted = false;
    }

    private void ResetToOriginalPosition()
    {
        if (hasBeenPositioned)
        {
            transform.localPosition = position;
            transform.localScale = scale;
        }
    }

    // ========== Мышиное управление (старое) ==========
    private void OnMouseDown()
    {
        if (inputMode != InputMode.Mouse) return;
        StartDrag(Input.mousePosition);
    }

    private void OnMouseDrag()
    {
        if (inputMode != InputMode.Mouse) return;
        if (Input.mousePosition != previousMousePosition)
        {
            previousMousePosition = Input.mousePosition;
            UpdateDrag(Input.mousePosition);
        }
    }

    private void OnMouseUp()
    {
        if (inputMode != InputMode.Mouse) return;
        EndDrag();
    }

    // ========== Сенсорное управление ==========
    private void Update()
    {
        if (inputMode != InputMode.Touch) return;

        foreach (Touch touch in Input.touches)
        {
            if (touch.phase == TouchPhase.Began)
            {
                // Если ожидаем завершения предыдущего драга из-за Cancel, но пришёл новый тач того же пальца – отменяем завершение
                if (cancelDelayCoroutine != null && touch.fingerId == activeTouchId)
                {
                    StopCoroutine(cancelDelayCoroutine);
                    cancelDelayCoroutine = null;
                    isDragging = true;
                    dragStarted = true; // продолжаем драг
                    continue;
                }

                if (activeTouchId == -1)
                {
                    Vector2 worldPoint = mainCamera.ScreenToWorldPoint(touch.position);
                    RaycastHit2D hit = Physics2D.Raycast(worldPoint, Vector2.zero);
                    if (hit.collider != null && hit.collider.gameObject == gameObject)
                    {
                        activeTouchId = touch.fingerId;
                        isDragging = true;
                        StartDrag(touch.position);
                    }
                }
            }
            else if (touch.fingerId == activeTouchId && isDragging)
            {
                if (touch.phase == TouchPhase.Moved || touch.phase == TouchPhase.Stationary)
                {
                    UpdateDrag(touch.position);
                }
                else if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled)
                {
                    // Запускаем отложенное завершение – чтобы игнорировать кратковременные потери касания
                    if (cancelDelayCoroutine != null)
                        StopCoroutine(cancelDelayCoroutine);
                    cancelDelayCoroutine = StartCoroutine(EndDragAfterDelay(touch.fingerId));
                    // Не сбрасываем activeTouchId сразу, чтобы восстановить при возврате
                    isDragging = false;
                }
            }
        }

        // Если отпустили палец вне списка (например, сбой), проверяем в корутине
    }

    private IEnumerator EndDragAfterDelay(int fingerId)
    {
        yield return new WaitForSeconds(touchCancelDelay);
        // Если за время ожидания не начался новый драг с тем же пальцем
        if (activeTouchId == fingerId && !isDragging)
        {
            EndDrag();
            activeTouchId = -1;
        }
        cancelDelayCoroutine = null;
    }

    private bool IsTouchActive(int fingerId)
    {
        foreach (Touch t in Input.touches)
            if (t.fingerId == fingerId)
                return true;
        return false;
    }

    // ========== Вспомогательные методы ==========
    private void SetChildSortingOrder(int order)
    {
        var renderers = GetComponentsInChildren<SpriteRenderer>();
        foreach (var renderer in renderers)
        {
            renderer.sortingOrder = order;
        }
    }

    private void UpdateDragPoint()
    {
        currentDragPoint = Vector2Int.RoundToInt((Vector2)transform.position - center - new Vector2(0.5f, 0.5f));
    }

    private void UpdateCollider()
    {
        var polyomino = Polyominus.Get(polyominoIndex);
        var rows = polyomino.GetLength(0);
        var cols = polyomino.GetLength(1);

        int minX = cols, maxX = 0, minY = rows, maxY = 0;
        bool hasActiveCells = false;

        for (var r = 0; r < rows; ++r)
        {
            for (var c = 0; c < cols; ++c)
            {
                if (polyomino[r, c] > 0)
                {
                    hasActiveCells = true;
                    if (c < minX) minX = c;
                    if (c > maxX) maxX = c;
                    if (r < minY) minY = r;
                    if (r > maxY) maxY = r;
                }
            }
        }

        if (hasActiveCells)
        {
            float figureCenterX = (minX + maxX) / 2f;
            float figureCenterY = (minY + maxY) / 2f;

            float width = maxX - minX + 1;
            float height = maxY - minY + 1;

            float scaledWidth = width + colliderScaleFactor;
            float scaledHeight = height + colliderScaleFactor;

            boxCollider.size = new Vector2(scaledWidth, scaledHeight);
            boxCollider.offset = new Vector2(figureCenterX - center.x, figureCenterY - center.y);
        }
    }

    public void SetPosition(Vector3 newLocalPosition)
    {
        transform.localPosition = newLocalPosition;
        UpdatePositionData();
    }

    public int GetPolyominoIndex()
    {
        return currentPolyominoIndex;
    }
}