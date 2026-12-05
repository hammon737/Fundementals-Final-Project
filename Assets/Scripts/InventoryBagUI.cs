using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public sealed class InventoryBagUI : MonoBehaviour
{
    [SerializeField] private BattleSystem battleSystem;
    [SerializeField] private TMP_FontAsset font;

    private GameState gameState;
    private GameObject panel;
    private GameObject hint;
    private TextMeshProUGUI itemList;

    private void Awake()
    {
        if (battleSystem == null)
            battleSystem = GetComponent<BattleSystem>();
        BuildUI();
    }

    private void Start()
    {
        gameState = GameState.Instance;
        if (gameState == null)
        {
            Debug.LogError("InventoryBagUI requires a GameState in the persistent game object.", this);
            enabled = false;
            return;
        }

        gameState.InventoryChanged += RefreshInventory;
        RefreshInventory();
    }

    private void OnDestroy()
    {
        if (gameState != null)
            gameState.InventoryChanged -= RefreshInventory;
    }

    private void Update()
    {
        if (battleSystem != null && battleSystem.IsBattleActive)
        {
            panel.SetActive(false);
            hint.SetActive(false);
            return;
        }

        hint.SetActive(true);
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
            return;

        if (keyboard.escapeKey.wasPressedThisFrame)
            panel.SetActive(false);
        else if (keyboard.iKey.wasPressedThisFrame)
            panel.SetActive(!panel.activeSelf);
    }

    private void BuildUI()
    {
        GameObject canvasObject = new GameObject(
            "Inventory Bag Canvas",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);

        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        hint = CreateText("Inventory Hint", canvasObject.transform, 28f, TextAlignmentOptions.Right);
        RectTransform hintRect = hint.GetComponent<RectTransform>();
        hintRect.anchorMin = new Vector2(1f, 1f);
        hintRect.anchorMax = new Vector2(1f, 1f);
        hintRect.pivot = new Vector2(1f, 1f);
        hintRect.anchoredPosition = new Vector2(-24f, -24f);
        hintRect.sizeDelta = new Vector2(280f, 44f);
        hint.GetComponent<TextMeshProUGUI>().text = "I  ITEM BAG";

        panel = new GameObject("Item Bag", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        panel.transform.SetParent(canvasObject.transform, false);
        RectTransform panelRect = panel.GetComponent<RectTransform>();
        panelRect.anchorMin = new Vector2(0.5f, 0.5f);
        panelRect.anchorMax = new Vector2(0.5f, 0.5f);
        panelRect.sizeDelta = new Vector2(560f, 500f);

        Image panelImage = panel.GetComponent<Image>();
        panelImage.color = new Color(0.04f, 0.05f, 0.09f, 0.96f);
        panelImage.raycastTarget = false;

        GameObject title = CreateText("Item Bag Title", panel.transform, 32f, TextAlignmentOptions.Center);
        RectTransform titleRect = title.GetComponent<RectTransform>();
        titleRect.anchorMin = new Vector2(0f, 1f);
        titleRect.anchorMax = new Vector2(1f, 1f);
        titleRect.pivot = new Vector2(0.5f, 1f);
        titleRect.anchoredPosition = new Vector2(0f, -24f);
        titleRect.sizeDelta = new Vector2(-48f, 52f);
        title.GetComponent<TextMeshProUGUI>().text = "ITEM BAG";

        GameObject contents = CreateText("Item Bag Contents", panel.transform, 25f, TextAlignmentOptions.TopLeft);
        RectTransform contentsRect = contents.GetComponent<RectTransform>();
        contentsRect.anchorMin = new Vector2(0f, 0f);
        contentsRect.anchorMax = new Vector2(1f, 1f);
        contentsRect.offsetMin = new Vector2(36f, 32f);
        contentsRect.offsetMax = new Vector2(-36f, -96f);
        itemList = contents.GetComponent<TextMeshProUGUI>();
        panel.SetActive(false);
    }

    private GameObject CreateText(string objectName, Transform parent, float fontSize, TextAlignmentOptions alignment)
    {
        GameObject textObject = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(TextMeshProUGUI));
        textObject.transform.SetParent(parent, false);

        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        text.font = font;
        text.fontSize = fontSize;
        text.color = Color.white;
        text.alignment = alignment;
        text.raycastTarget = false;
        return textObject;
    }

    private void RefreshInventory()
    {
        if (itemList == null || gameState == null)
            return;

        StringBuilder contents = new StringBuilder();
        foreach (InventoryStack stack in gameState.Inventory)
        {
            if (stack == null || stack.Item == null || stack.Quantity <= 0)
                continue;

            if (contents.Length > 0)
                contents.AppendLine();
            contents.Append(stack.Item.DisplayName);
            contents.Append("  x");
            contents.Append(stack.Quantity);
        }

        itemList.text = contents.Length == 0 ? "Your item bag is empty." : contents.ToString();
    }
}
