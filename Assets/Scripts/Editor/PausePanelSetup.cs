#if UNITY_EDITOR
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class PausePanelSetup
{
    private const string PausePanelName = "Pause_Panel";

    [MenuItem("Dark Minutes/TV2 Setup/MVP Polish - Create PausePanel UI")]
    public static void SetupPausePanelInScene()
    {
        Canvas targetCanvas = ResolveTargetCanvas();
        if (targetCanvas == null)
        {
            Debug.LogError("[PausePanelSetup] Không tìm thấy InGameHUD_Canvas hoặc Canvas nào trong Scene hiện tại!");
            return;
        }

        // Lấy TMP_FontAsset từ text hiện có trong Canvas để hiển thị tiếng Việt đồng bộ
        TMP_FontAsset sharedFont = null;
        TextMeshProUGUI existingTmp = targetCanvas.GetComponentInChildren<TextMeshProUGUI>(true);
        if (existingTmp != null)
        {
            sharedFont = existingTmp.font;
        }

        // Xóa Pause_Panel cũ nếu đã tồn tại để dựng lại sạch sẽ
        Transform existingPanelTf = targetCanvas.transform.Find(PausePanelName);
        if (existingPanelTf != null)
        {
            Undo.DestroyObjectImmediate(existingPanelTf.gameObject);
        }

        // 1. Nền phủ tối toàn màn hình (chặn click xuyên xuống gameplay)
        GameObject pausePanel = CreateUIObject(PausePanelName, targetCanvas.transform);
        RectTransform panelRect = pausePanel.GetComponent<RectTransform>();
        StretchFull(panelRect);

        Image overlayImg = pausePanel.AddComponent<Image>();
        overlayImg.color = new Color(0.03f, 0.04f, 0.07f, 0.78f);
        overlayImg.raycastTarget = true;

        // 2. Hộp menu ở giữa màn hình
        GameObject box = CreateUIObject("PauseBox", pausePanel.transform);
        RectTransform boxRect = box.GetComponent<RectTransform>();
        boxRect.anchorMin = new Vector2(0.5f, 0.5f);
        boxRect.anchorMax = new Vector2(0.5f, 0.5f);
        boxRect.pivot = new Vector2(0.5f, 0.5f);
        boxRect.sizeDelta = new Vector2(460f, 390f);
        boxRect.anchoredPosition = Vector2.zero;

        Image boxImg = box.AddComponent<Image>();
        boxImg.color = new Color(0.08f, 0.10f, 0.15f, 0.96f);

        // Thanh viền nhấn phía trên đồng bộ phong cách Defeat/Victory Panel
        GameObject topBar = CreateUIObject("TopAccentBar", box.transform);
        RectTransform barRect = topBar.GetComponent<RectTransform>();
        barRect.anchorMin = new Vector2(0f, 1f);
        barRect.anchorMax = new Vector2(1f, 1f);
        barRect.pivot = new Vector2(0.5f, 1f);
        barRect.sizeDelta = new Vector2(0f, 6f);
        barRect.anchoredPosition = Vector2.zero;

        Image barImg = topBar.AddComponent<Image>();
        barImg.color = new Color(0.25f, 0.82f, 1f, 1f);

        // 3. Tiêu đề & dòng gợi ý phím Esc
        CreateText(
            "TitleText",
            box.transform,
            "TẠM DỪNG",
            sharedFont,
            38f,
            FontStyles.Bold,
            new Color(0.85f, 0.96f, 1f, 1f),
            new Vector2(0f, 130f),
            new Vector2(400f, 54f)
        );

        CreateText(
            "SubtitleText",
            box.transform,
            "NHẤN ESC ĐỂ TIẾP TỤC CHIẾN ĐẤU",
            sharedFont,
            15f,
            FontStyles.Normal,
            new Color(0.65f, 0.72f, 0.82f, 1f),
            new Vector2(0f, 88f),
            new Vector2(400f, 28f)
        );

        // 4. 3 nút chức năng: Tiếp tục / Chơi lại / Về Hub
        Button resumeBtn = CreateButton(
            "ResumeBtn",
            box.transform,
            "TIẾP TỤC (RESUME)",
            sharedFont,
            new Color(0.14f, 0.56f, 0.42f, 1f),
            new Vector2(0f, 16f),
            new Vector2(320f, 54f)
        );

        Button restartBtn = CreateButton(
            "RestartBtn",
            box.transform,
            "CHƠI LẠI (RESTART)",
            sharedFont,
            new Color(0.18f, 0.44f, 0.72f, 1f),
            new Vector2(0f, -54f),
            new Vector2(320f, 54f)
        );

        Button hubBtn = CreateButton(
            "HubBtn",
            box.transform,
            "VỀ HUB (HUB)",
            sharedFont,
            new Color(0.56f, 0.22f, 0.25f, 1f),
            new Vector2(0f, -124f),
            new Vector2(320f, 54f)
        );

        // 5. Gắn PauseUIController lên cùng Canvas với HUD/Upgrade/GameOver UI
        PauseUIController pauseCtrl = targetCanvas.GetComponent<PauseUIController>();
        if (pauseCtrl == null)
        {
            pauseCtrl = Undo.AddComponent<PauseUIController>(targetCanvas.gameObject);
        }

        SerializedObject ctrlSO = new SerializedObject(pauseCtrl);
        ctrlSO.FindProperty("pausePanel").objectReferenceValue = pausePanel;
        ctrlSO.FindProperty("resumeButton").objectReferenceValue = resumeBtn;
        ctrlSO.FindProperty("restartButton").objectReferenceValue = restartBtn;
        ctrlSO.FindProperty("hubButton").objectReferenceValue = hubBtn;
        ctrlSO.ApplyModifiedProperties();

        // Mặc định ẩn khi chưa Pause
        pausePanel.SetActive(false);

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Selection.activeGameObject = pausePanel;

        Debug.Log("[PausePanelSetup] Đã dựng Pause_Panel và liên kết PauseUIController trên InGameHUD_Canvas. Nhấn Ctrl+S để lưu Scene.", pausePanel);
    }

    private static Canvas ResolveTargetCanvas()
    {
        GameObject hudCanvasObj = GameObject.Find("InGameHUD_Canvas");
        if (hudCanvasObj != null)
        {
            Canvas c = hudCanvasObj.GetComponent<Canvas>();
            if (c != null) return c;
        }

        HUDController hud = Object.FindFirstObjectByType<HUDController>();
        if (hud != null)
        {
            Canvas c = hud.GetComponentInParent<Canvas>();
            if (c != null) return c;
        }

        return Object.FindFirstObjectByType<Canvas>();
    }

    private static GameObject CreateUIObject(string name, Transform parent)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        Undo.RegisterCreatedObjectUndo(obj, $"Create {name}");
        obj.transform.SetParent(parent, false);
        return obj;
    }

    private static void StretchFull(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static TextMeshProUGUI CreateText(
        string name,
        Transform parent,
        string content,
        TMP_FontAsset font,
        float fontSize,
        FontStyles style,
        Color color,
        Vector2 anchoredPos,
        Vector2 size)
    {
        GameObject obj = CreateUIObject(name, parent);
        RectTransform rect = obj.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = anchoredPos;
        rect.sizeDelta = size;

        TextMeshProUGUI tmp = obj.AddComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        tmp.text = content;
        tmp.fontSize = fontSize;
        tmp.fontStyle = style;
        tmp.color = color;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;
        return tmp;
    }

    private static Button CreateButton(
        string name,
        Transform parent,
        string label,
        TMP_FontAsset font,
        Color bgColor,
        Vector2 anchoredPos,
        Vector2 size)
    {
        GameObject btnObj = CreateUIObject(name, parent);
        RectTransform rect = btnObj.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = anchoredPos;
        rect.sizeDelta = size;

        Image img = btnObj.AddComponent<Image>();
        img.color = bgColor;

        Button btn = btnObj.AddComponent<Button>();
        ColorBlock colors = btn.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
        colors.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
        btn.colors = colors;

        GameObject labelObj = CreateUIObject("Label", btnObj.transform);
        RectTransform labelRect = labelObj.GetComponent<RectTransform>();
        StretchFull(labelRect);

        TextMeshProUGUI tmp = labelObj.AddComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        tmp.text = label;
        tmp.fontSize = 20f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.color = Color.white;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;

        return btn;
    }
}
#endif
