// Assets/Scripts/UI/MainMenuBackgroundPresenter.cs
// 总注释：挂 Canvas/Main 主界面背景表现；负责两类轻量 UI 动效。长文本沿各自行文本地方向循环滚动，背景做鼠标反向平滑视差。

using System.Collections.Generic;
using LiangWu.GameFeel;
using TMPro;
using UnityEngine;

public sealed class MainMenuBackgroundPresenter : MonoBehaviour
{
    [Header("Scene Refs")]
    [SerializeField] private Canvas canvasRoot;
    [SerializeField] private RectTransform background;
    [SerializeField] private RectTransform backgroundTextsRoot;
    [SerializeField] private bool autoFindOnAwake = true;

    [Header("Text Scroll")]
    [SerializeField] private bool useUnscaledTime = true;
    [SerializeField] private float rowScrollSpeed = 90f;
    [SerializeField] private float perRowSpeedOffset = 8f;
    [SerializeField] private bool disableRowRaycastTarget = true;
    [SerializeField, Min(0f)] private float tileSpacing = 0f;
    [SerializeField, Min(3)] private int minTilesPerRow = 5;
    [SerializeField] private bool hideTemplateRowsAtRuntime = true;

    [Header("Background Parallax")]
    [SerializeField] private Vector2 parallaxRange = new Vector2(50f, 50f);
    [SerializeField, Range(0f, 4f)] private float parallaxDampingRatio = 0.82f;
    [SerializeField, Min(0f)] private float parallaxFrequency = 3.4f;

    private readonly List<RowRuntime> _rows = new List<RowRuntime>(8);

    private RectTransform _canvasRect;
    private Vector2 _backgroundBaseAnchoredPosition;
    private SpringFloat _backgroundXSpring;
    private SpringFloat _backgroundYSpring;
    private RectTransform _runtimeTextsRoot;
    private bool _initialized;
    private bool _rowsBuilt;

    private sealed class RowRuntime
    {
        public RectTransform template;
        public TextMeshProUGUI templateTmp;
        public Vector2 baseAnchoredPosition;
        public float tileWidth;
        public float offset;
        public float speed;
        public float direction;
        public Vector2 moveAxisInParent;
        public RectTransform[] tiles;
    }

    private void Awake()
    {
        InitializeForRuntime();
    }

    private void OnEnable()
    {
        InitializeForRuntime();
        SnapBackgroundToMouseTarget();
    }

    private void Update()
    {
        if (!_initialized)
        {
            return;
        }

        float dt = useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
        if (dt <= 0f)
        {
            return;
        }

        UpdateRowScroll(dt);
        UpdateBackgroundParallax(dt);
    }

    public void InitializeForRuntime()
    {
        if (_initialized)
        {
            return;
        }

        if (autoFindOnAwake)
        {
            TryAutoFindRefs();
        }

        if (canvasRoot == null || background == null || backgroundTextsRoot == null)
        {
            return;
        }

        _canvasRect = canvasRoot.transform as RectTransform;
        if (_canvasRect == null)
        {
            return;
        }

        _backgroundBaseAnchoredPosition = background.anchoredPosition;
        _backgroundXSpring = new SpringFloat(_backgroundBaseAnchoredPosition.x);
        _backgroundYSpring = new SpringFloat(_backgroundBaseAnchoredPosition.y);

        BuildRowsIfNeeded();
        _initialized = true;
    }

    private void TryAutoFindRefs()
    {
        if (canvasRoot == null)
        {
            canvasRoot = GetComponentInParent<Canvas>(true);
        }

        if (background == null)
        {
            Transform found = transform.Find("Background");
            if (found != null)
            {
                background = found as RectTransform;
            }
        }

        if (backgroundTextsRoot == null)
        {
            Transform found = transform.Find("BackgroundTexts");
            if (found != null)
            {
                backgroundTextsRoot = found as RectTransform;
            }
        }
    }

    private void BuildRowsIfNeeded()
    {
        if (_rowsBuilt || backgroundTextsRoot == null)
        {
            return;
        }

        _rows.Clear();
        EnsureRuntimeTextsRoot();

        int originalChildCount = backgroundTextsRoot.childCount;
        for (int i = 0; i < originalChildCount; i++)
        {
            RectTransform rowRect = backgroundTextsRoot.GetChild(i) as RectTransform;
            if (rowRect == null)
            {
                continue;
            }

            if (rowRect.name.Contains("_ScrollClone"))
            {
                continue;
            }

            TextMeshProUGUI rowTmp = rowRect.GetComponent<TextMeshProUGUI>();
            if (rowTmp == null)
            {
                continue;
            }

            rowTmp.ForceMeshUpdate();
            if (disableRowRaycastTarget)
            {
                rowTmp.raycastTarget = false;
            }

            float tileWidth = Mathf.Max(rowRect.rect.width, rowTmp.preferredWidth) + Mathf.Max(0f, tileSpacing);
            if (tileWidth <= 1f)
            {
                tileWidth = 2000f;
            }

            RowRuntime runtime = new RowRuntime();
            runtime.template = rowRect;
            runtime.templateTmp = rowTmp;
            runtime.baseAnchoredPosition = rowRect.anchoredPosition;
            runtime.tileWidth = tileWidth;
            runtime.direction = ((i % 2) == 0) ? 1f : -1f; // 1/3/5/7 正向，2/4/6 反向
            runtime.speed = Mathf.Max(0f, rowScrollSpeed + perRowSpeedOffset * i);
            runtime.offset = 0f;
            runtime.moveAxisInParent = EvaluateRowMoveAxisInParent(rowRect);
            runtime.tiles = CreateRuntimeTiles(rowRect, runtime.moveAxisInParent, tileWidth);

            if (hideTemplateRowsAtRuntime)
            {
                rowRect.gameObject.SetActive(false);
            }
            else
            {
                rowTmp.maskable = false;
            }

            _rows.Add(runtime);
        }

        _rowsBuilt = true;
    }

    private void EnsureRuntimeTextsRoot()
    {
        if (_runtimeTextsRoot != null)
        {
            return;
        }

        Transform existing = transform.Find("BackgroundTexts_Runtime");
        if (existing != null)
        {
            _runtimeTextsRoot = existing as RectTransform;
            return;
        }

        GameObject rootGo = new GameObject("BackgroundTexts_Runtime", typeof(RectTransform));
        _runtimeTextsRoot = rootGo.transform as RectTransform;
        _runtimeTextsRoot.SetParent(backgroundTextsRoot.parent, false);
        _runtimeTextsRoot.SetSiblingIndex(backgroundTextsRoot.GetSiblingIndex());
        _runtimeTextsRoot.anchorMin = backgroundTextsRoot.anchorMin;
        _runtimeTextsRoot.anchorMax = backgroundTextsRoot.anchorMax;
        _runtimeTextsRoot.pivot = backgroundTextsRoot.pivot;
        _runtimeTextsRoot.anchoredPosition = backgroundTextsRoot.anchoredPosition;
        _runtimeTextsRoot.sizeDelta = backgroundTextsRoot.sizeDelta;
        _runtimeTextsRoot.localScale = backgroundTextsRoot.localScale;
        _runtimeTextsRoot.localRotation = backgroundTextsRoot.localRotation;
    }

    private RectTransform[] CreateRuntimeTiles(RectTransform template, Vector2 moveAxisInParent, float tileWidth)
    {
        int tileCount = Mathf.Max(minTilesPerRow, EvaluateRecommendedTileCount(moveAxisInParent, tileWidth));
        if ((tileCount & 1) == 0)
        {
            tileCount += 1;
        }

        RectTransform[] tiles = new RectTransform[tileCount];
        int centerIndex = tileCount / 2;

        for (int i = 0; i < tileCount; i++)
        {
            int relativeIndex = i - centerIndex;
            GameObject cloneGo = Instantiate(template.gameObject, _runtimeTextsRoot);
            cloneGo.name = template.gameObject.name + "_ScrollClone_" + relativeIndex;
            cloneGo.SetActive(true);

            RectTransform cloneRect = cloneGo.transform as RectTransform;
            cloneRect.anchorMin = template.anchorMin;
            cloneRect.anchorMax = template.anchorMax;
            cloneRect.pivot = template.pivot;
            cloneRect.sizeDelta = template.sizeDelta;
            cloneRect.localScale = template.localScale;
            cloneRect.localRotation = template.localRotation;
            cloneRect.anchoredPosition = template.anchoredPosition + moveAxisInParent * (relativeIndex * tileWidth);

            TextMeshProUGUI cloneTmp = cloneGo.GetComponent<TextMeshProUGUI>();
            if (cloneTmp != null)
            {
                cloneTmp.raycastTarget = false;
                cloneTmp.maskable = false;
                cloneTmp.ForceMeshUpdate();
            }

            tiles[i] = cloneRect;
        }

        return tiles;
    }

    private int EvaluateRecommendedTileCount(Vector2 moveAxisInParent, float tileWidth)
    {
        RectTransform referenceRect = _canvasRect != null ? _canvasRect : backgroundTextsRoot;
        if (referenceRect == null)
        {
            return 5;
        }

        Rect rect = referenceRect.rect;
        float projectedSpan = Mathf.Abs(moveAxisInParent.x) * rect.width + Mathf.Abs(moveAxisInParent.y) * rect.height;
        float safeTileWidth = Mathf.Max(1f, tileWidth);
        int needed = Mathf.CeilToInt(projectedSpan / safeTileWidth);

        return needed + 4;
    }

    private void UpdateRowScroll(float dt)
    {
        if (_rows.Count == 0)
        {
            return;
        }

        for (int i = 0; i < _rows.Count; i++)
        {
            RowRuntime row = _rows[i];
            if (row == null || row.tiles == null || row.tiles.Length == 0)
            {
                continue;
            }

            float tileWidth = Mathf.Max(1f, row.tileWidth);
            row.offset += row.speed * row.direction * dt;
            row.offset = Mathf.Repeat(row.offset + tileWidth * 0.5f, tileWidth) - tileWidth * 0.5f;

            int centerIndex = row.tiles.Length / 2;
            for (int tileIndex = 0; tileIndex < row.tiles.Length; tileIndex++)
            {
                int relativeIndex = tileIndex - centerIndex;
                float axisOffset = row.offset + relativeIndex * tileWidth;
                ApplyRowTilePosition(row.tiles[tileIndex], row.baseAnchoredPosition, row.moveAxisInParent, axisOffset);
            }
        }
    }

    private static void ApplyRowTilePosition(RectTransform rect, Vector2 basePos, Vector2 moveAxisInParent, float axisOffset)
    {
        if (rect == null)
        {
            return;
        }

        rect.anchoredPosition = basePos + moveAxisInParent * axisOffset;
    }

    private static Vector2 EvaluateRowMoveAxisInParent(RectTransform rowRect)
    {
        if (rowRect == null)
        {
            return Vector2.right;
        }

        Vector3 rightInWorld = rowRect.TransformDirection(Vector3.right);
        Transform parent = rowRect.parent;
        if (parent != null)
        {
            Vector3 rightInParent = parent.InverseTransformDirection(rightInWorld);
            Vector2 axis = new Vector2(rightInParent.x, rightInParent.y);
            if (axis.sqrMagnitude > 0.0001f)
            {
                return axis.normalized;
            }
        }

        float z = rowRect.localEulerAngles.z * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(z), Mathf.Sin(z)).normalized;
    }

    private void UpdateBackgroundParallax(float dt)
    {
        if (background == null || _canvasRect == null)
        {
            return;
        }

        Vector2 target = EvaluateParallaxTargetFromMouse();

        _backgroundXSpring.SetTarget(target.x);
        _backgroundYSpring.SetTarget(target.y);

        float x = _backgroundXSpring.Step(dt, parallaxDampingRatio, parallaxFrequency);
        float y = _backgroundYSpring.Step(dt, parallaxDampingRatio, parallaxFrequency);
        background.anchoredPosition = new Vector2(x, y);
    }

    private void SnapBackgroundToMouseTarget()
    {
        if (background == null)
        {
            return;
        }

        Vector2 target = EvaluateParallaxTargetFromMouse();
        _backgroundXSpring.SnapTo(target.x);
        _backgroundYSpring.SnapTo(target.y);
        background.anchoredPosition = target;
    }

    private Vector2 EvaluateParallaxTargetFromMouse()
    {
        if (_canvasRect == null)
        {
            return _backgroundBaseAnchoredPosition;
        }

        Camera eventCamera = null;
        if (canvasRoot != null && canvasRoot.renderMode != RenderMode.ScreenSpaceOverlay)
        {
            eventCamera = canvasRoot.worldCamera;
        }

        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            _canvasRect,
            Input.mousePosition,
            eventCamera,
            out Vector2 localPoint);

        Rect rect = _canvasRect.rect;
        float halfWidth = Mathf.Max(1f, rect.width * 0.5f);
        float halfHeight = Mathf.Max(1f, rect.height * 0.5f);

        Vector2 normalized = new Vector2(
            Mathf.Clamp(localPoint.x / halfWidth, -1f, 1f),
            Mathf.Clamp(localPoint.y / halfHeight, -1f, 1f));

        return _backgroundBaseAnchoredPosition + new Vector2(
            normalized.x * parallaxRange.x,
            normalized.y * parallaxRange.y);
    }
}
