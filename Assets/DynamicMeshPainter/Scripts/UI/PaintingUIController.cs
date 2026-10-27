using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Jeevsan.DynamicMeshPainter;

namespace Jeevsan.DynamicMeshPainter.UI
{
    public class PaintingUIController : MonoBehaviour
    {
        [Header("Paint Controller")]
        public StandalonePaintController paintController;

        [Header("Tool Buttons")]
        public Button btnPaint;
        public Button btnErase;
        public Button btnPick;
        public Button btnFill;
        public Button btnUndo;
        public Button btnRedo;
        public Button btnClearAll;

        [Header("Projection Button")]
        public Button btnToggleProjection;

        [Header("Brush Settings")]
        public Slider sliderBrushSize;

        [Header("Color UI")]
        public Image colorPickerImage;
        public Image colorPreview;

        [Header("Color Picker Settings")]
        public Texture2D colorPickerTexture;

        [Header("Projection Sprites")]
        public Sprite uv2dSprite;
        public Sprite project3dSprite;

        private EventTrigger colorPickerTrigger;
        private EventTrigger.Entry pointerDownEntry;
        private EventTrigger.Entry dragEntry;

        private PaintProjectionMode currentProjectionMode =
            PaintProjectionMode.UV2D;

        private void Start()
        {
            FindPaintController();

            SetupToolButtons();
            SetupBrushSlider();
            SetupColorPicker();
            SetupProjectionMode();

            UpdateActiveButton(btnPaint);
            UpdateColorPreview();

            SetProjectionMode(PaintProjectionMode.UV2D);
        }

        private void OnDestroy()
        {
            RemoveButtonListeners();
            RemoveSliderListener();
            RemoveColorPickerListeners();
            RemoveProjectionListener();
        }

        private void Update()
        {
            UpdateColorPreview();
        }

        // ---------------------------------------------------------------------
        // Initialization
        // ---------------------------------------------------------------------

        private void FindPaintController()
        {
            if (paintController == null)
            {
                paintController =
                    Object.FindFirstObjectByType<StandalonePaintController>();
            }
        }

        private void SetupToolButtons()
        {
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
        }

        private void SetupBrushSlider()
        {
            if (sliderBrushSize == null)
                return;

            sliderBrushSize.minValue = 0.005f;
            sliderBrushSize.maxValue = 0.4f;

            sliderBrushSize.onValueChanged.AddListener(OnBrushSizeChanged);

            if (paintController != null)
            {
                sliderBrushSize.SetValueWithoutNotify(
                    paintController.ActiveSize
                );
            }
        }

        private void SetupProjectionMode()
        {
            if (btnToggleProjection == null)
                return;

            btnToggleProjection.onClick.AddListener(
                OnToggleProjectionClicked
            );
        }

        private void SetupColorPicker()
        {
            if (colorPickerImage == null)
                return;

            if (colorPickerTexture == null)
            {
                GenerateColorPickerTexture();
            }

            colorPickerTrigger =
                colorPickerImage.GetComponent<EventTrigger>();

            if (colorPickerTrigger == null)
            {
                colorPickerTrigger =
                    colorPickerImage.gameObject.AddComponent<EventTrigger>();
            }

            if (colorPickerTrigger.triggers == null)
            {
                colorPickerTrigger.triggers =
                    new List<EventTrigger.Entry>();
            }

            pointerDownEntry = new EventTrigger.Entry
            {
                eventID = EventTriggerType.PointerDown
            };

            pointerDownEntry.callback.AddListener(
                OnColorPickerPointerDown
            );

            colorPickerTrigger.triggers.Add(pointerDownEntry);

            dragEntry = new EventTrigger.Entry
            {
                eventID = EventTriggerType.Drag
            };

            dragEntry.callback.AddListener(
                OnColorPickerDrag
            );

            colorPickerTrigger.triggers.Add(dragEntry);
        }

        // ---------------------------------------------------------------------
        // Cleanup
        // ---------------------------------------------------------------------

        private void RemoveButtonListeners()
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
        }

        private void RemoveSliderListener()
        {
            if (sliderBrushSize != null)
            {
                sliderBrushSize.onValueChanged.RemoveListener(
                    OnBrushSizeChanged
                );
            }
        }

        private void RemoveProjectionListener()
        {
            if (btnToggleProjection != null)
            {
                btnToggleProjection.onClick.RemoveListener(
                    OnToggleProjectionClicked
                );
            }
        }

        private void RemoveColorPickerListeners()
        {
            if (colorPickerTrigger == null)
                return;

            if (pointerDownEntry != null)
            {
                pointerDownEntry.callback.RemoveListener(
                    OnColorPickerPointerDown
                );

                colorPickerTrigger.triggers.Remove(pointerDownEntry);
            }

            if (dragEntry != null)
            {
                dragEntry.callback.RemoveListener(
                    OnColorPickerDrag
                );

                colorPickerTrigger.triggers.Remove(dragEntry);
            }
        }

        // ---------------------------------------------------------------------
        // Paint Tools
        // ---------------------------------------------------------------------

        private void OnPaintClicked()
        {
            if (paintController == null)
                return;

            paintController.SetBrushMode(BrushMode.Paint);
            UpdateActiveButton(btnPaint);
        }

        private void OnEraseClicked()
        {
            if (paintController == null)
                return;

            paintController.SetBrushMode(BrushMode.Erase);
            UpdateActiveButton(btnErase);
        }

        private void OnPickClicked()
        {
            if (paintController == null)
                return;

            paintController.EnableEyedropper();
            UpdateActiveButton(btnPick);
        }

        private void OnFillClicked()
        {
            if (paintController == null)
                return;

            paintController.SetBrushMode(BrushMode.Fill);
            UpdateActiveButton(btnFill);
        }

        // ---------------------------------------------------------------------
        // Undo, Redo, Clear
        // ---------------------------------------------------------------------

        public void OnClick_Undo()
        {
            RuntimeMeshPainter canvas = GetLastPaintedCanvas();

            if (canvas != null)
                canvas.Undo();
        }

        public void OnClick_Redo()
        {
            RuntimeMeshPainter canvas = GetLastPaintedCanvas();

            if (canvas != null)
                canvas.Redo();
        }

        public void OnClick_Clear()
        {
            RuntimeMeshPainter canvas = GetLastPaintedCanvas();

            if (canvas != null)
                canvas.Clear();
        }

        private RuntimeMeshPainter GetLastPaintedCanvas()
        {
            if (paintController == null)
                return null;

            return paintController.LastPaintedCanvas;
        }

        // ---------------------------------------------------------------------
        // Brush Size
        // ---------------------------------------------------------------------

        private void OnBrushSizeChanged(float size)
        {
            if (paintController != null)
            {
                paintController.SetBrushSize(size);
            }
        }

        // ---------------------------------------------------------------------
        // Projection Mode
        // ---------------------------------------------------------------------

        private void OnToggleProjectionClicked()
        {
            if (currentProjectionMode == PaintProjectionMode.UV2D)
            {
                SetProjectionMode(PaintProjectionMode.Project3D);
            }
            else
            {
                SetProjectionMode(PaintProjectionMode.UV2D);
            }
        }

        private void SetProjectionMode(
            PaintProjectionMode projectionMode
        )
        {
            currentProjectionMode = projectionMode;

            if (paintController != null)
            {
                paintController.ProjectionMode = projectionMode;
            }

            UpdateProjectionSprite();
        }

        private void UpdateProjectionSprite()
        {
            if (btnToggleProjection == null)
                return;

            Image buttonImage = btnToggleProjection.image;

            if (buttonImage == null)
                return;

            if (currentProjectionMode == PaintProjectionMode.UV2D)
            {
                buttonImage.sprite = uv2dSprite;
            }
            else
            {
                buttonImage.sprite = project3dSprite;
            }
        }

        // ---------------------------------------------------------------------
        // Active Button State
        // ---------------------------------------------------------------------

        private void UpdateActiveButton(Button activeButton)
        {
            if (btnPaint != null)
                btnPaint.interactable = activeButton != btnPaint;

            if (btnErase != null)
                btnErase.interactable = activeButton != btnErase;

            if (btnPick != null)
                btnPick.interactable = activeButton != btnPick;

            if (btnFill != null)
                btnFill.interactable = activeButton != btnFill;
        }

        // ---------------------------------------------------------------------
        // Color Picker
        // ---------------------------------------------------------------------

        private void GenerateColorPickerTexture()
        {
            const int width = 256;
            const int height = 256;

            colorPickerTexture = new Texture2D(
                width,
                height,
                TextureFormat.RGBA32,
                false
            );

            colorPickerTexture.wrapMode = TextureWrapMode.Clamp;
            colorPickerTexture.filterMode = FilterMode.Bilinear;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float hue = (float)x / (width - 1);
                    float saturation = (float)y / (height - 1);

                    Color color = Color.HSVToRGB(
                        hue,
                        saturation,
                        1f
                    );

                    colorPickerTexture.SetPixel(x, y, color);
                }
            }

            colorPickerTexture.Apply();

            colorPickerImage.sprite = Sprite.Create(
                colorPickerTexture,
                new Rect(0, 0, width, height),
                new Vector2(0.5f, 0.5f)
            );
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
            if (eventData == null)
                return;

            if (colorPickerImage == null)
                return;

            if (colorPickerTexture == null)
                return;

            if (paintController == null)
                return;

            RectTransform rectTransform =
                colorPickerImage.rectTransform;

            bool wasInsideRect =
                RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    rectTransform,
                    eventData.position,
                    eventData.pressEventCamera,
                    out Vector2 localPoint
                );

            if (!wasInsideRect)
                return;

            Rect rect = rectTransform.rect;

            float normalizedX = Mathf.Clamp01(
                (localPoint.x - rect.x) / rect.width
            );

            float normalizedY = Mathf.Clamp01(
                (localPoint.y - rect.y) / rect.height
            );

            Color pickedColor =
                colorPickerTexture.GetPixelBilinear(
                    normalizedX,
                    normalizedY
                );

            paintController.SetColor(pickedColor);
            UpdateColorPreview(pickedColor);
        }

        private void UpdateColorPreview()
        {
            if (paintController == null)
                return;

            UpdateColorPreview(paintController.ActiveColor);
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