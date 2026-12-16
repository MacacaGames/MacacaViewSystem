using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using static MacacaGames.ViewSystem.SafePadding;

namespace MacacaGames.ViewSystem.Tests
{
    public class SafePaddingTests
    {
        RectTransform root, page;
        SimulatedSafePadding padding;
        PerEdgeValues edges;

        RectTransform Child(string name, RectTransform parent)
        {
            var child = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            child.SetParent(parent, false);
            child.anchorMin = Vector2.zero;
            child.anchorMax = Vector2.one;
            child.sizeDelta = Vector2.zero;
            return child;
        }

        ViewElement Control(string name, RectTransform parent)
        {
            var go = Child(name, parent).gameObject;
            go.SetActive(false);
            var element = go.AddComponent<ViewElement>();
            element.transition = ViewElement.TransitionType.ActiveSwitch;
            go.SetActive(true);
            return element;
        }

        [SetUp]
        public void SetUp()
        {
            root = Child("Window", null);
            root.gameObject.AddComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            root.sizeDelta = new Vector2(1000, 1200);
            page = Child("Page", root);
            padding = page.gameObject.AddComponent<SimulatedSafePadding>();
            edges = new ViewSystemBaseSetting().edgeValues;
            padding.size = new Vector2Int(1000, 1200);
            padding.area = new Rect(40, 20, 950, 1150);
            padding.SetPaddingValue(edges);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(root.gameObject);
            ViewSystemUtilitys.ClearRectTransformCache();
        }

        void Expect(float left, float bottom, float right, float top)
        {
            Assert.That(page.offsetMin.x, Is.EqualTo(left).Within(0.001f), "left");
            Assert.That(page.offsetMin.y, Is.EqualTo(bottom).Within(0.001f), "bottom");
            Assert.That(-page.offsetMax.x, Is.EqualTo(right).Within(0.001f), "right");
            Assert.That(-page.offsetMax.y, Is.EqualTo(top).Within(0.001f), "top");
            Assert.That(page.rect.width, Is.GreaterThanOrEqualTo(0));
            Assert.That(page.rect.height, Is.GreaterThanOrEqualTo(0));
        }

        [TestCase(1000, 1200, 40, 20, 0, 0, TestName = "SplitViewLeft")]
        [TestCase(1000, 1200, 0, 20, 48, 0, TestName = "SplitViewRight")]
        [TestCase(1200, 900, 0, 20, 0, 0, TestName = "InnerFourByThree")]
        [TestCase(900, 1200, 0, 20, 0, 44, TestName = "InnerPortrait")]
        [TestCase(900, 2000, 84, 34, 0, 12, TestName = "OuterPortrait")]
        [TestCase(2000, 900, 0, 34, 84, 0, TestName = "OuterLandscape")]
        [TestCase(1280, 720, 0, 0, 0, 0, TestName = "NoInsets")]
        [TestCase(400, 1024, 22, 9, 10, 38, TestName = "NarrowWindow")]
        public void Window(int w, int h, int l, int b, int r, int t)
        {
            root.sizeDelta = new Vector2(w, h);
            padding.size = new Vector2Int(w, h);
            padding.area = new Rect(l, b, w - l - r, h - b - t);
            padding.SetPaddingValue(edges);
            Expect(l, b, r, t);
        }

        [UnityTest]
        public IEnumerator RotateWithoutSizeChange()
        {
            Expect(40, 20, 10, 30);
            padding.area = new Rect(10, 30, 950, 1150);
            yield return null;
            Expect(10, 30, 40, 20);
        }

        [UnityTest]
        public IEnumerator FoldUnfoldAndScale()
        {
            for (int i = 0; i < 3; ++i)
            {
                padding.size = new Vector2Int(2400, 1800);
                padding.area = new Rect(0, 40, 2400, 1760);
                root.sizeDelta = new Vector2(1200, 900);
                yield return null;
                Expect(0, 20, 0, 0);
                padding.size = new Vector2Int(900, 2000);
                padding.area = new Rect(80, 40, 820, 1960);
                root.sizeDelta = new Vector2(450, 1000);
                yield return null;
                Expect(40, 20, 0, 0);
            }
        }

        [UnityTest]
        public IEnumerator WindowResizesWithUnchangedSafeRect()
        {
            padding.size = new Vector2Int(2000, 2400);
            yield return null;
            Expect(20, 10, 505, 615);
        }

        [UnityTest]
        public IEnumerator InvalidSnapshotsKeepLastLayoutAndRecover()
        {
            padding.size = Vector2Int.zero;
            yield return null;
            Expect(40, 20, 10, 30);
            padding.size = new Vector2Int(1000, 1200);
            foreach (var invalid in new[] { Rect.zero, new Rect(float.NaN, 0, 10, 10),
                new Rect(0, 0, float.PositiveInfinity, 80), new Rect(1001, 0, 50, 80) })
            {
                padding.area = invalid;
                yield return null;
                Expect(40, 20, 10, 30);
            }
            padding.area = new Rect(-1, 0, 1002, 1201);
            yield return null;
            Expect(0, 0, 0, 0);
        }

        [Test]
        public void FlipTwiceAndChangePivot()
        {
            page.pivot = new Vector2(0.25f, 1);
            padding.SetPaddingValue(edges, true);
            Expect(10, 30, 40, 20);
            padding.SetPaddingValue(edges, false);
            Expect(40, 20, 10, 30);
        }

        [Test]
        public void PageOverrideAndInfluenceDoNotMutateGlobal()
        {
            padding.SetPaddingValue(new PerEdgeValues
            {
                top = EdgeEvaluationMode.On, left = EdgeEvaluationMode.On,
                influence = 0.5f, influenceLeft = 0.25f
            });
            Expect(5, 0, 0, 15);
            padding.SetPaddingValue(new PerEdgeValues());
            Expect(0, 0, 0, 0);
            padding.SetPaddingValue(edges);
            Expect(40, 20, 10, 30);
        }

        [Test]
        public void InsetParentIsNotPaddedTwice()
        {
            var parent = Child("CustomRoot", root);
            parent.offsetMin = new Vector2(25, 80);
            parent.offsetMax = new Vector2(-20, -8);
            page.SetParent(parent, false);
            padding.SetPaddingValue(edges);
            Expect(15, 0, 0, 22);
        }

        [Test]
        public void ReenableUsesNewMetrics()
        {
            padding.enabled = false;
            padding.area = new Rect(0, 0, 1000, 1200);
            padding.enabled = true;
            Expect(0, 0, 0, 0);
        }

        [UnityTest]
        public IEnumerator DualModeUsesWindowAspect()
        {
            const System.Reflection.BindingFlags flags =
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            var orientation = typeof(SafePadding).GetField("orientationType", flags);
            orientation.SetValue(padding, System.Enum.Parse(orientation.FieldType, "Dual"));
            typeof(SafePadding).GetField("landscapePaddings", flags).SetValue(padding,
                new PerEdgeValues { right = EdgeEvaluationMode.On, influenceRight = 0.5f });
            root.sizeDelta = new Vector2(1800, 1000);
            padding.size = new Vector2Int(1800, 1000);
            padding.area = new Rect(50, 20, 1700, 970);
            yield return null;
            Expect(0, 0, 25, 0);
            root.sizeDelta = new Vector2(1000, 1200);
            padding.size = new Vector2Int(1000, 1200);
            padding.area = new Rect(40, 20, 950, 1150);
            yield return null;
            Expect(40, 20, 10, 30);
        }

        [Test]
        public void GlobalAndLocalFlipReachTheSamePageRoot()
        {
            const System.Reflection.BindingFlags flags =
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            var host = Child("InactiveController", root);
            host.gameObject.SetActive(false);
            var controller = host.gameObject.AddComponent<ViewController>();
            var data = ScriptableObject.CreateInstance<ViewSystemSaveData>();
            try
            {
                data.globalSetting = new ViewSystemBaseSetting { flipPadding = true };
                typeof(ViewController).GetField("saveData", flags).SetValue(controller, data);
                var method = typeof(ViewController).GetMethod("ApplySafePadding", flags);
                var model = new ViewPage();
                method.Invoke(controller, new object[] { padding, model });
                Expect(10, 30, 40, 20);
                model.useGlobalSafePadding = false;
                model.edgeValues.left = EdgeEvaluationMode.On;
                method.Invoke(controller, new object[] { padding, model });
                Expect(40, 0, 0, 0);
                model.flipPadding = true;
                method.Invoke(controller, new object[] { padding, model });
                Expect(0, 0, 40, 0);
                Assert.AreEqual(EdgeEvaluationMode.On, data.globalSetting.edgeValues.right);
            }
            finally { Object.DestroyImmediate(data); }
        }

        [Test]
        public void WindowBreakPointReflowsPageStateAndOverlay()
        {
            const System.Reflection.BindingFlags flags =
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            var host = Child("InactiveController", root);
            host.gameObject.SetActive(false);
            var controller = host.gameObject.AddComponent<ViewController>();
            var type = typeof(ViewController);
            var baseType = typeof(ViewControllerBase);
            type.GetField("windowBreakPoint", flags).SetValue(controller, "Wide");
            type.GetField("windowMinAspect", flags).SetValue(controller, 1.2f);
            var resize = type.GetMethod("UpdateWindowBreakPoint", flags);
            var model = new ViewPage { runtimePageRoot = page };
            var overlay = new ViewPage { runtimePageRoot = page, viewPageType = ViewPage.ViewPageType.Overlay };
            var state = new ViewState();
            baseType.GetProperty("currentViewPage").SetValue(controller, model);
            baseType.GetProperty("currentViewState").SetValue(controller, state);
            var overlays = (System.Collections.IDictionary)baseType.GetField("overlayPageStatusDict", flags).GetValue(controller);
            overlays.Add("Overlay", new ViewSystemUtilitys.OverlayPageStatus { viewPage = overlay });
            var views = new View[] { model, state, overlay };
            foreach (var view in views)
            {
                var element = Control("Control", page);
                var item = new ViewPageItem { runtimeViewElement = element, runtimeParent = page };
                item.defaultTransformDatas.rectTransformFlag = ViewElement.RectTransformFlag.SizeDelta;
                item.defaultTransformDatas.rectTransformData.sizeDelta = new Vector2(40, 30);
                var wide = new BreakPointViewElementTransform { breakPointName = "Wide" };
                wide.transformData.rectTransformFlag = ViewElement.RectTransformFlag.SizeDelta;
                wide.transformData.rectTransformData.sizeDelta = new Vector2(160, 30);
                item.breakPointViewElementTransforms.Add(wide);
                view.viewPageItems.Add(item);
            }
            controller.SetBreakPoint("Manual");
            resize.Invoke(controller, new object[] { new Vector2Int(1200, 900) });
            foreach (var view in views)
                Assert.AreEqual(160, view.viewPageItems[0].runtimeViewElement.rectTransform.sizeDelta.x);
            resize.Invoke(controller, new object[] { new Vector2Int(480, 900) });
            foreach (var view in views)
                Assert.AreEqual(40, view.viewPageItems[0].runtimeViewElement.rectTransform.sizeDelta.x);
            CollectionAssert.AreEquivalent(new[] { "Manual" }, controller.GetActiveBreakPoints());
        }

        [Test]
        public void PoolKeysKeepDifferentSourcesSeparate()
        {
            var storage = Child("Storage", root).gameObject.AddComponent<ViewElementPool>();
            var pool = root.gameObject.AddComponent<ViewElementRuntimePool>();
            pool.Init(storage);
            var a = Control("A", root);
            var b = Control("B", root);
            var first = pool.RequestViewElement(a);
            pool.RecoveryViewElement(first);
            var second = pool.RequestViewElement(b);
            Assert.AreNotEqual(first.PoolKey, second.PoolKey);
            Assert.AreSame(first, pool.RequestViewElement(a));
        }

        [UnityTest]
        public IEnumerator ProductionWindowUsesRealCanvasScaler()
        {
            var screen = new GameObject("Overlay", typeof(RectTransform), typeof(Canvas));
            try
            {
                var canvas = screen.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                var scaler = screen.AddComponent<UnityEngine.UI.CanvasScaler>();
                scaler.scaleFactor = 2;
                page = Child("ActualPage", (RectTransform)screen.transform);
                page.gameObject.AddComponent<SafePadding>().SetPaddingValue(edges);
                yield return null;
                Canvas.ForceUpdateCanvases();
                var area = Screen.safeArea;
                Assert.Greater(area.width, 0);
                Expect(area.xMin / canvas.scaleFactor, area.yMin / canvas.scaleFactor,
                    (Screen.width - area.xMax) / canvas.scaleFactor,
                    (Screen.height - area.yMax) / canvas.scaleFactor);
            }
            finally { Object.DestroyImmediate(screen); }
        }

        [Test]
        public void CachedPageMovesToNewParentAndCanBeRecreated()
        {
            var parent = Child("Other", root);
            var first = ViewSystemUtilitys.CreatePageTransform("DuoTestPage", root, 1, "Default");
            var second = ViewSystemUtilitys.CreatePageTransform("DuoTestPage", parent, 2, "Default");
            Assert.AreSame(first, second);
            Assert.AreSame(parent, second.rectTransform.parent);
            Object.DestroyImmediate(second.rectTransform.gameObject);
            var third = ViewSystemUtilitys.CreatePageTransform("DuoTestPage", root, 3, "Default");
            Assert.AreNotSame(second, third);
            Assert.AreSame(third, ViewSystemUtilitys.CreatePageTransform("DuoTestPage", root, 4, "Default"));
        }
    }
}
