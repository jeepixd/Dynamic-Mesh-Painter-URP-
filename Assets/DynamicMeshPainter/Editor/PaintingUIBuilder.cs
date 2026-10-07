using UnityEngine;
using UnityEditor;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using Jeevsan.DynamicMeshPainter.UI;
using System.IO;

namespace Jeevsan.DynamicMeshPainter.EditorScripts
{
    public class PaintingUIBuilder
    {
        [MenuItem("Tools/Dynamic Mesh Painter/Generate UI Prefab")]
        public static void GenerateUIPrefab()
        {
            // 1. Create Canvas
            GameObject canvasObj = new GameObject("PaintingUI_Canvas");
            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            
            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.matchWidthOrHeight = 0.5f;

            canvasObj.AddComponent<GraphicRaycaster>();

            // 2. Add PaintingUIController
            PaintingUIController uiController = canvasObj.AddComponent<PaintingUIController>();

            // 3. Create Safe Area Panel
            GameObject panelObj = new GameObject("SafeAreaPanel");
            panelObj.transform.SetParent(canvasObj.transform, false);
            RectTransform panelRect = panelObj.AddComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0, 0);
            panelRect.anchorMax = new Vector2(1, 1);
            panelRect.offsetMin = new Vector2(50, 50);
            panelRect.offsetMax = new Vector2(-50, -50);

            // 4. Create Toolbar Panel (Bottom)
            GameObject toolbarObj = new GameObject("Toolbar");
            toolbarObj.transform.SetParent(panelObj.transform, false);
            RectTransform toolbarRect = toolbarObj.AddComponent<RectTransform>();
            toolbarRect.anchorMin = new Vector2(0, 0);
            toolbarRect.anchorMax = new Vector2(1, 0);
            toolbarRect.pivot = new Vector2(0.5f, 0);
            toolbarRect.anchoredPosition = Vector2.zero;
            toolbarRect.sizeDelta = new Vector2(0, 200);

            Image toolbarBg = toolbarObj.AddComponent<Image>();
            toolbarBg.color = new Color(0, 0, 0, 0.5f);

            HorizontalLayoutGroup hlGroup = toolbarObj.AddComponent<HorizontalLayoutGroup>();
            hlGroup.childAlignment = TextAnchor.MiddleCenter;
            hlGroup.childControlWidth = true;
            hlGroup.childControlHeight = true;
            hlGroup.childForceExpandWidth = true;
            hlGroup.childForceExpandHeight = true;
            hlGroup.spacing = 20;
            hlGroup.padding = new RectOffset(20, 20, 20, 20);

            // Create Buttons
            uiController.btnPaint = CreateButton("Btn_Paint", "Paint", toolbarObj.transform);
            uiController.btnErase = CreateButton("Btn_Erase", "Erase", toolbarObj.transform);
            uiController.btnPick = CreateButton("Btn_Pick", "Pick", toolbarObj.transform);

            // 5. Create Color Picker (Top Right)
            GameObject colorPickerObj = new GameObject("ColorPicker");
            colorPickerObj.transform.SetParent(panelObj.transform, false);
            RectTransform colorRect = colorPickerObj.AddComponent<RectTransform>();
            colorRect.anchorMin = new Vector2(1, 1);
            colorRect.anchorMax = new Vector2(1, 1);
            colorRect.pivot = new Vector2(1, 1);
            colorRect.anchoredPosition = new Vector2(-20, -20);
            colorRect.sizeDelta = new Vector2(300, 300);

            Image colorImage = colorPickerObj.AddComponent<Image>();
            uiController.colorPickerImage = colorImage;

            // 6. Create Color Preview (Below Color Picker)
            GameObject colorPreviewObj = new GameObject("ColorPreview");
            colorPreviewObj.transform.SetParent(panelObj.transform, false);
            RectTransform previewRect = colorPreviewObj.AddComponent<RectTransform>();
            previewRect.anchorMin = new Vector2(1, 1);
            previewRect.anchorMax = new Vector2(1, 1);
            previewRect.pivot = new Vector2(1, 1);
            previewRect.anchoredPosition = new Vector2(-20, -340);
            previewRect.sizeDelta = new Vector2(300, 50);

            Image previewImage = colorPreviewObj.AddComponent<Image>();
            uiController.colorPreview = previewImage;

            // 7. Create Brush Size Slider (Above Toolbar)
            GameObject sliderObj = CreateSlider("BrushSizeSlider", panelObj.transform, out Slider slider);
            uiController.sliderBrushSize = slider;
            
            RectTransform sliderRect = sliderObj.GetComponent<RectTransform>();
            sliderRect.anchorMin = new Vector2(0.5f, 0);
            sliderRect.anchorMax = new Vector2(0.5f, 0);
            sliderRect.pivot = new Vector2(0.5f, 0);
            sliderRect.anchoredPosition = new Vector2(0, 250); // Above toolbar
            sliderRect.sizeDelta = new Vector2(600, 50);

            // Add EventSystem if one does not exist (we just create it as a child to keep prefab self-contained?
            // Actually it's better not to put EventSystem in prefab, let users have one in the scene.

            // Save Prefab
            string dir = "Assets/DynamicMeshPainter/Prefabs";
            if (!AssetDatabase.IsValidFolder("Assets/DynamicMeshPainter/Prefabs"))
            {
                AssetDatabase.CreateFolder("Assets/DynamicMeshPainter", "Prefabs");
            }

            string prefabPath = $"{dir}/PaintingUI.prefab";
            PrefabUtility.SaveAsPrefabAsset(canvasObj, prefabPath);

            // Cleanup
            GameObject.DestroyImmediate(canvasObj);

            Debug.Log($"Successfully generated UI Prefab at {prefabPath}");
        }

        private static Button CreateButton(string name, string text, Transform parent)
        {
            GameObject btnObj = new GameObject(name);
            btnObj.transform.SetParent(parent, false);
            
            Image img = btnObj.AddComponent<Image>();
            img.color = Color.white;
            
            Button btn = btnObj.AddComponent<Button>();
            btn.targetGraphic = img;

            GameObject textObj = new GameObject("Text");
            textObj.transform.SetParent(btnObj.transform, false);
            RectTransform textRect = textObj.AddComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.sizeDelta = Vector2.zero;

            Text txt = textObj.AddComponent<Text>();
            txt.text = text;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = Color.black;
            txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            return btn;
        }

        private static GameObject CreateSlider(string name, Transform parent, out Slider slider)
        {
            GameObject sliderObj = new GameObject(name);
            sliderObj.transform.SetParent(parent, false);
            
            RectTransform sliderRect = sliderObj.AddComponent<RectTransform>();
            
            GameObject bgObj = new GameObject("Background");
            bgObj.transform.SetParent(sliderObj.transform, false);
            Image bgImg = bgObj.AddComponent<Image>();
            bgImg.color = Color.darkGray;
            RectTransform bgRect = bgObj.GetComponent<RectTransform>();
            bgRect.anchorMin = new Vector2(0, 0.25f);
            bgRect.anchorMax = new Vector2(1, 0.75f);
            bgRect.sizeDelta = Vector2.zero;

            GameObject fillAreaObj = new GameObject("Fill Area");
            fillAreaObj.transform.SetParent(sliderObj.transform, false);
            RectTransform fillAreaRect = fillAreaObj.AddComponent<RectTransform>();
            fillAreaRect.anchorMin = new Vector2(0, 0.25f);
            fillAreaRect.anchorMax = new Vector2(1, 0.75f);
            fillAreaRect.sizeDelta = Vector2.zero;

            GameObject fillObj = new GameObject("Fill");
            fillObj.transform.SetParent(fillAreaObj.transform, false);
            Image fillImg = fillObj.AddComponent<Image>();
            fillImg.color = Color.white;
            RectTransform fillRect = fillObj.GetComponent<RectTransform>();
            fillRect.anchorMin = new Vector2(0, 0);
            fillRect.anchorMax = new Vector2(0, 1);
            fillRect.sizeDelta = Vector2.zero;

            GameObject handleAreaObj = new GameObject("Handle Slide Area");
            handleAreaObj.transform.SetParent(sliderObj.transform, false);
            RectTransform handleAreaRect = handleAreaObj.AddComponent<RectTransform>();
            handleAreaRect.anchorMin = new Vector2(0, 0);
            handleAreaRect.anchorMax = new Vector2(1, 1);
            handleAreaRect.sizeDelta = Vector2.zero;

            GameObject handleObj = new GameObject("Handle");
            handleObj.transform.SetParent(handleAreaObj.transform, false);
            Image handleImg = handleObj.AddComponent<Image>();
            handleImg.color = Color.white;
            RectTransform handleRect = handleObj.GetComponent<RectTransform>();
            handleRect.anchorMin = new Vector2(0, 0);
            handleRect.anchorMax = new Vector2(0, 1);
            handleRect.sizeDelta = new Vector2(20, 0);

            slider = sliderObj.AddComponent<Slider>();
            slider.fillRect = fillRect;
            slider.handleRect = handleRect;
            slider.targetGraphic = handleImg;
            slider.direction = Slider.Direction.LeftToRight;
            
            return sliderObj;
        }
    }
}
