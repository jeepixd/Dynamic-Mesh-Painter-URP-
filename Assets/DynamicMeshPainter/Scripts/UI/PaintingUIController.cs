using UnityEngine;
using UnityEngine.UI;
using Jeevsan.DynamicMeshPainter;
using UnityEngine.EventSystems;
using System.Collections.Generic;

namespace Jeevsan.DynamicMeshPainter.UI
{
    public class PaintingUIController : MonoBehaviour
    {
        public StandalonePaintController paintController;

        [Header("UI References")]
        public Button btnPaint;
        public Button btnErase;
        public Button btnPick;
        public Button btnFill;
        public Button btnUndo;
        public Button btnRedo;
        public Button btnClearAll;

        public Slider sliderBrushSize;
        public Image colorPickerImage;
        public Image colorPreview;

        [Header("Color Picker Settings")]
        public Texture2D colorPickerTexture;

        private EventTrigger colorPickerTrigger;

        private void Start()
        {
            if (paintController == null)
            {
                paintController = Object.FindFirstObjectByType<StandalonePaintController>();
            }

            if (btnPaint != null)
                btnPaint.onClick.AddListener(OnPaintClicked);

            if (btnErase != null)
                btnErase.onClick.AddListener(OnEraseClicked);

            if (btnPick != null)
                btnPick.onClick.AddListener(OnPickClicked);

            if (btnFill != null)
                btnFill.onClick.AddListener(OnFillClicked);

            if (btnUndo != null)
                btnUndo.onClick.AddListener(OnClick_Undo);

            if (btnRedo != null)
                btnRedo.onClick.AddListener(OnClick_Redo);

            if (btnClearAll != null)
                btnClearAll.onClick.AddListener(OnClick_Clear);

            if (sliderBrushSize != null)
            {
                sliderBrushSize.minValue = 0.005f;
                sliderBrushSize.maxValue = 0.4f;
                sliderBrushSize.onValueChanged.AddListener(OnBrushSizeChanged);

                if (paintController != null)
                {
                    sliderBrushSize.SetValueWithoutNotify(paintController.ActiveSize);
                }
            }

            if (colorPickerTexture == null && colorPickerImage != null)
            {
                GenerateColorPickerTexture();
            }

            SetupColorPickerEvents();

            UpdateActiveButton(btnPaint);

            if (paintController != null)
            {
                UpdateColorPreview(paintController.ActiveColor);
            }
        }

        private void OnDestroy()
        {
            if (btnPaint != null)
                btnPaint.onClick.RemoveListener(OnPaintClicked);

            if (btnErase != null)
                btnErase.onClick.RemoveListener(OnEraseClicked);

            if (btnPick != null)
                btnPick.onClick.RemoveListener(OnPickClicked);

            if (btnFill != null)
                btnFill.onClick.RemoveListener(OnFillClicked);

            if (btnUndo != null)
                btnUndo.onClick.RemoveListener(OnClick_Undo);

            if (btnRedo != null)
                btnRedo.onClick.RemoveListener(OnClick_Redo);

            if (btnClearAll != null)
                btnClearAll.onClick.RemoveListener(OnClick_Clear);

            if (sliderBrushSize != null)
                sliderBrushSize.onValueChanged.RemoveListener(OnBrushSizeChanged);

            if (colorPickerTrigger != null)
            {
                colorPickerTrigger.triggers.Clear();
            }
        }

        private void Update()
        {
            if (paintController != null && colorPreview != null &&
                colorPreview.color != paintController.ActiveColor)
            {
                UpdateColorPreview(paintController.ActiveColor);
            }
        }

        private void GenerateColorPickerTexture()
        {
            const int width = 256;
            const int height = 256;

            colorPickerTexture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            colorPickerTexture.wrapMode = TextureWrapMode.Clamp;
            colorPickerTexture.filterMode = FilterMode.Bilinear;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float hue = (float)x / (width - 1);
                    float saturation = (float)y / (height - 1);

                    colorPickerTexture.SetPixel(
                        x,
                        y,
                        Color.HSVToRGB(hue, saturation, 1f)
                    );
                }
            }

            colorPickerTexture.Apply();

            colorPickerImage.sprite = Sprite.Create(
                colorPickerTexture,
                new Rect(0, 0, width, height),
                new Vector2(0.5f, 0.5f)
            );
        }

        private void SetupColorPickerEvents()
        {
            if (colorPickerImage == null)
                return;

            colorPickerTrigger = colorPickerImage.GetComponent<EventTrigger>();

            if (colorPickerTrigger == null)
            {
                colorPickerTrigger = colorPickerImage.gameObject.AddComponent<EventTrigger>();
            }

            if (colorPickerTrigger.triggers == null)
            {
                colorPickerTrigger.triggers = new List<EventTrigger.Entry>();
            }

            EventTrigger.Entry pointerDownEntry = new EventTrigger.Entry
            {
                eventID = EventTriggerType.PointerDown
            };

            pointerDownEntry.callback.AddListener(OnColorPickerPointerDown);
            colorPickerTrigger.triggers.Add(pointerDownEntry);

            EventTrigger.Entry dragEntry = new EventTrigger.Entry
            {
                eventID = EventTriggerType.Drag
            };

            dragEntry.callback.AddListener(OnColorPickerDrag);
            colorPickerTrigger.triggers.Add(dragEntry);
        }

        private void OnPaintClicked()
        {
            if (paintController != null)
                paintController.SetBrushMode(BrushMode.Paint);

            UpdateActiveButton(btnPaint);
        }

        private void OnEraseClicked()
        {
            if (paintController != null)
                paintController.SetBrushMode(BrushMode.Erase);

            UpdateActiveButton(btnErase);
        }

        private void OnPickClicked()
        {
            if (paintController != null)
                paintController.EnableEyedropper();

            UpdateActiveButton(btnPick);
        }

        private void OnFillClicked()
        {
            if (paintController != null)
                paintController.SetBrushMode(BrushMode.Fill);

            UpdateActiveButton(btnFill);
        }

        public void OnClick_Undo()
        {
            if (paintController == null)
                return;

            RuntimeMeshPainter canvas = paintController.LastPaintedCanvas;

            if (canvas != null)
                canvas.Undo();
        }

        public void OnClick_Redo()
        {
            if (paintController == null)
                return;

            RuntimeMeshPainter canvas = paintController.LastPaintedCanvas;

            if (canvas != null)
                canvas.Redo();
        }

        public void OnClick_Clear()
        {
            if (paintController == null)
                return;

            RuntimeMeshPainter canvas = paintController.LastPaintedCanvas;

            if (canvas != null)
                canvas.Clear();
        }

        private void OnBrushSizeChanged(float size)
        {
            if (paintController != null)
                paintController.SetBrushSize(size);
        }

        private void UpdateActiveButton(Button activeBtn)
        {
            if (btnPaint != null)
                btnPaint.interactable = activeBtn != btnPaint;

            if (btnErase != null)
                btnErase.interactable = activeBtn != btnErase;

            if (btnPick != null)
                btnPick.interactable = activeBtn != btnPick;

            if (btnFill != null)
                btnFill.interactable = activeBtn != btnFill;
        }

        public void OnColorPickerPointerDown(BaseEventData data)
        {
            PickColor(data as PointerEventData);
        }

        public void OnColorPickerDrag(BaseEventData data)
        {
            PickColor(data as PointerEventData);
        }

        private void PickColor(PointerEventData eventData)
        {
            if (eventData == null ||
                colorPickerImage == null ||
                paintController == null ||
                colorPickerTexture == null)
            {
                return;
            }

            RectTransform rectTransform = colorPickerImage.rectTransform;

            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                rectTransform,
                eventData.position,
                eventData.pressEventCamera,
                out Vector2 localPoint))
            {
                Rect rect = rectTransform.rect;

                float x = Mathf.Clamp01((localPoint.x - rect.x) / rect.width);
                float y = Mathf.Clamp01((localPoint.y - rect.y) / rect.height);

                Color pickedColor = colorPickerTexture.GetPixelBilinear(x, y);

                paintController.SetColor(pickedColor);
                UpdateColorPreview(pickedColor);
            }
        }

        private void UpdateColorPreview(Color color)
        {
            if (colorPreview != null)
                colorPreview.color = color;
        }
    }
}