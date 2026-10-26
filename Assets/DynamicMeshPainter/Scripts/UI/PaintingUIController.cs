using UnityEngine;
using UnityEngine.UI;
using Jeevsan.DynamicMeshPainter;
using UnityEngine.EventSystems;

namespace Jeevsan.DynamicMeshPainter.UI
{
    public class PaintingUIController : MonoBehaviour
    {
        public StandalonePaintController paintController;

        [Header("UI References")]
        public Button btnPaint;
        public Button btnErase;
        public Button btnPick;
        public Slider sliderBrushSize;
        public Image colorPickerImage;
        public Image colorPreview;
        
        [Header("Color Picker Settings")]
        public Texture2D colorPickerTexture;

        private void Start()
        {
            if (paintController == null)
            {
                paintController = Object.FindFirstObjectByType<StandalonePaintController>();
            }

            if (btnPaint != null) btnPaint.onClick.AddListener(OnPaintClicked);
            if (btnErase != null) btnErase.onClick.AddListener(OnEraseClicked);
            if (btnPick != null) btnPick.onClick.AddListener(OnPickClicked);
            
            if (sliderBrushSize != null)
            {
                sliderBrushSize.minValue = 0.005f;
                sliderBrushSize.maxValue = 0.4f;
                sliderBrushSize.onValueChanged.AddListener(OnBrushSizeChanged);
                if (paintController != null)
                {
                    sliderBrushSize.value = paintController.ActiveSize;
                }
            }
            
            if (colorPickerTexture == null && colorPickerImage != null)
            {
                GenerateColorPickerTexture();
            }

            if (colorPickerImage != null)
            {
                EventTrigger trigger = colorPickerImage.gameObject.GetComponent<EventTrigger>();
                if (trigger == null) trigger = colorPickerImage.gameObject.AddComponent<EventTrigger>();

                EventTrigger.Entry pdEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
                pdEntry.callback.AddListener((data) => OnColorPickerPointerDown(data));
                trigger.triggers.Add(pdEntry);

                EventTrigger.Entry dragEntry = new EventTrigger.Entry { eventID = EventTriggerType.Drag };
                dragEntry.callback.AddListener((data) => OnColorPickerDrag(data));
                trigger.triggers.Add(dragEntry);
            }

            UpdateActiveButton(btnPaint);
            if (paintController != null)
            {
                UpdateColorPreview(paintController.ActiveColor);
            }
        }

        private void Update()
        {
            if (paintController != null && colorPreview != null)
            {
                if (colorPreview.color != paintController.ActiveColor)
                {
                    UpdateColorPreview(paintController.ActiveColor);
                }
            }
        }

        private void GenerateColorPickerTexture()
        {
            int width = 256;
            int height = 256;
            colorPickerTexture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float hue = (float)x / width;
                    float saturation = (float)y / height;
                    Color color = Color.HSVToRGB(hue, saturation, 1f);
                    colorPickerTexture.SetPixel(x, y, color);
                }
            }
            colorPickerTexture.Apply();
            colorPickerImage.sprite = Sprite.Create(colorPickerTexture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f));
        }

        private void OnPaintClicked()
        {
            if (paintController != null)
            {
                paintController.SetBrushMode(BrushMode.Paint);
            }
            UpdateActiveButton(btnPaint);
        }

        private void OnEraseClicked()
        {
            if (paintController != null)
            {
                paintController.SetBrushMode(BrushMode.Erase);
            }
            UpdateActiveButton(btnErase);
        }

        private void OnPickClicked()
        {
            if (paintController != null)
            {
                paintController.EnableEyedropper();
            }
            UpdateActiveButton(btnPick);
        }

        private void OnBrushSizeChanged(float size)
        {
            if (paintController != null)
            {
                paintController.SetBrushSize(size);
            }
        }

        private void UpdateActiveButton(Button activeBtn)
        {
            if (btnPaint != null) btnPaint.interactable = (activeBtn != btnPaint);
            if (btnErase != null) btnErase.interactable = (activeBtn != btnErase);
            if (btnPick != null) btnPick.interactable = (activeBtn != btnPick);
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
            if (eventData == null) return;
            if (colorPickerImage == null || paintController == null || colorPickerTexture == null) return;

            RectTransform rectTransform = colorPickerImage.rectTransform;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, eventData.position, eventData.pressEventCamera, out Vector2 localPoint))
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
            {
                colorPreview.color = color;
            }
        }
    }
}
