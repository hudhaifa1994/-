using MaN.Gameplay.CameraRig;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MaN.Tests.EditMode
{
    /// <summary>
    /// اختبارات الكاميرات: معيار P4-AC-3 (تبديل < 100ms)، الاتجاه، والحدود.
    ///
    /// ما لا يمكن اختباره في EditMode: التقاط الإدخال الفعلي (Input System).
    /// لذلك نستخدم واجهات برمجية (SwitchTo / PlaceAt / ApplyImmediate) وهي
    /// نفس ما يستدعيه الإدخال — فالمسار مُختبَر، والمتبقى ربط المفاتيح فقط.
    /// </summary>
    public sealed class CameraControllerTests
    {
        private GameObject _cameraRoot;
        private CameraModeController _controller;
        private RtsCameraRig _rts;
        private FieldCameraRig _field;

        [SetUp]
        public void SetUp()
        {
            _cameraRoot = new GameObject("CameraTests");

            var rtsGo = new GameObject("RTS Camera");
            rtsGo.transform.SetParent(_cameraRoot.transform);
            rtsGo.AddComponent<Camera>();
            _rts = rtsGo.AddComponent<RtsCameraRig>();

            var fieldGo = new GameObject("Field Camera");
            fieldGo.transform.SetParent(_cameraRoot.transform);
            fieldGo.AddComponent<Camera>();
            _field = fieldGo.AddComponent<FieldCameraRig>();

            var controllerGo = new GameObject("Camera Controller");
            controllerGo.transform.SetParent(_cameraRoot.transform);
            _controller = controllerGo.AddComponent<CameraModeController>();

            // نضبط المراجع بالانعكاس لأن ScriptableObject Inspector غير متاح
            SetField(_controller, "_rtsRig", _rts);
            SetField(_controller, "_fieldRig", _field);
            SetField(_controller, "_startMode", CameraModeController.Mode.Rts);

            _rts.SetInputEnabled(false);
            _field.SetInputEnabled(false);
        }

        [TearDown]
        public void TearDown()
        {
            if (_cameraRoot != null) Object.DestroyImmediate(_cameraRoot);
        }

        private static void SetField(object target, string name, object value)
        {
            var field = target.GetType().GetField(name,
                System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.NonPublic |
                System.Reflection.BindingFlags.Public);

            if (field != null) field.SetValue(target, value);
        }

        [Test]
        public void SwitchTo_Rts_IsActive()
        {
            _controller.SwitchTo(CameraModeController.Mode.Rts);

            Assert.That(_controller.CurrentMode, Is.EqualTo(CameraModeController.Mode.Rts));
            Assert.IsTrue(_rts.gameObject.activeSelf);
            Assert.IsFalse(_field.gameObject.activeSelf);
        }

        [Test]
        public void SwitchTo_Field_ActivatesFieldDeactivatesRts()
        {
            _controller.SwitchTo(CameraModeController.Mode.Field);

            Assert.That(_controller.CurrentMode, Is.EqualTo(CameraModeController.Mode.Field));
            Assert.IsTrue(_field.gameObject.activeSelf);
            Assert.IsFalse(_rts.gameObject.activeSelf);
        }

        [Test]
        public void SwitchTo_IsFast_Under100Milliseconds()
        {
            _controller.SwitchTo(CameraModeController.Mode.Rts);

            float ms = _controller.SwitchTo(CameraModeController.Mode.Field);

            // P4-AC-3: < 100ms. عمليًا < 5ms لأنها تبديل تفعيل فقط.
            Assert.That(ms, Is.LessThan(100f), $"التبديل استغرق {ms:F2}ms.");
        }

        [Test]
        public void Toggle_AlternatesModes()
        {
            _controller.SwitchTo(CameraModeController.Mode.Rts);

            _controller.Toggle();
            Assert.That(_controller.CurrentMode, Is.EqualTo(CameraModeController.Mode.Field));

            _controller.Toggle();
            Assert.That(_controller.CurrentMode, Is.EqualTo(CameraModeController.Mode.Rts));
        }

        [Test]
        public void SwitchTo_IncrementsSwitchCount()
        {
            _controller.SwitchTo(CameraModeController.Mode.Field);
            _controller.SwitchTo(CameraModeController.Mode.Rts);

            Assert.That(_controller.SwitchCount, Is.GreaterThanOrEqualTo(1));
        }

        [Test]
        public void SwitchTo_SameModeTwice_IsFree()
        {
            _controller.SwitchTo(CameraModeController.Mode.Rts);
            float ms = _controller.SwitchTo(CameraModeController.Mode.Rts);

            Assert.That(ms, Is.EqualTo(0f));
        }

        [Test]
        public void ModeChanged_FiresOnSwitch()
        {
            _controller.SwitchTo(CameraModeController.Mode.Rts);

            CameraModeController.Mode reported = CameraModeController.Mode.Cinematic;
            _controller.ModeChanged += (mode, _) => reported = mode;

            _controller.SwitchTo(CameraModeController.Mode.Field);

            Assert.That(reported, Is.EqualTo(CameraModeController.Mode.Field));
        }

        // ── الكاميرا الاستراتيجية ──

        [Test]
        public void Rts_PositionIsAboveAndBehindFocus()
        {
            _rts.ApplyImmediate();

            Assert.That(_rts.transform.position.y, Is.GreaterThan(0f), "الكاميرا فوق الأرض.");
            Assert.That(_rts.FocusPoint, Is.EqualTo(Vector3.zero).Within(0.001f));
        }

        [Test]
        public void Rts_FocusOn_MovesFocus()
        {
            _rts.FocusOn(new Vector3(1000f, 0f, 500f));
            _rts.ApplyImmediate();

            Assert.That(_rts.FocusPoint.x, Is.EqualTo(1000f).Within(0.01f));
            Assert.That(_rts.FocusPoint.z, Is.EqualTo(500f).Within(0.01f));
        }

        [Test]
        public void Rts_Recenter_ReturnsToOrigin()
        {
            _rts.FocusOn(new Vector3(3000f, 0f, 3000f));
            _rts.ApplyImmediate();

            _rts.Recenter();

            Assert.That(_rts.FocusPoint.magnitude, Is.LessThan(0.01f));
        }

        [Test]
        public void Rts_FieldBounds_AreStored()
        {
            _rts.SetFieldBounds(4000f, 4000f);
            _rts.SetFieldBounds(-100f, -100f);

            // حدود سالبة تُصفَّر (لا تقييد)
            _rts.SetDesiredFocus(new Vector3(9000f, 0f, 9000f));
            _rts.ApplyImmediate();

            Assert.That(_rts.FocusPoint.x, Is.EqualTo(9000f).Within(0.01f),
                "حدود ملغاة → لا قصّ.");
        }

        [Test]
        public void Rts_ViewRadius_IsPositiveAndFinite()
        {
            _rts.ApplyImmediate();

            Assert.That(_rts.ViewRadiusMeters, Is.GreaterThan(0f));
            Assert.That(float.IsInfinity(_rts.ViewRadiusMeters), Is.False);
        }

        [Test]
        public void Rts_InputCanBeDisabled()
        {
            _rts.SetInputEnabled(false);
            Assert.IsFalse(_rts.UseInput);

            _rts.SetInputEnabled(true);
            Assert.IsTrue(_rts.UseInput);
        }

        [Test]
        public void Rts_FocusMovedEvent_Fires()
        {
            bool fired = false;
            _rts.FocusMoved += _ => fired = true;

            _rts.FocusOn(new Vector3(500f, 0f, 0f));

            Assert.IsTrue(fired);
        }

        [Test]
        public void Rts_RotationLooksAtFocus()
        {
            _rts.FocusOn(new Vector3(0f, 0f, 1000f));
            _rts.ApplyImmediate();

            Vector3 toFocus = (_rts.FocusPoint - _rts.transform.position).normalized;
            float dot = Vector3.Dot(_rts.transform.forward, toFocus);

            Assert.That(dot, Is.GreaterThan(0.999f), "الكاميرا يجب أن تنظر للبؤرة تمامًا.");
        }

        // ── الكاميرا الميدانية ──

        [Test]
        public void Field_PlaceAt_MovesPivot()
        {
            _field.PlaceAt(new Vector3(200f, 0f, 300f));

            Assert.That(_field.Pivot.x, Is.EqualTo(200f).Within(0.01f));
            Assert.That(_field.Pivot.z, Is.EqualTo(300f).Within(0.01f));
        }

        [Test]
        public void Field_CameraIsBehindPivot()
        {
            _field.PlaceAt(Vector3.zero, yawDegrees: 0f);

            // yaw 0 → خلف = -Z
            Assert.That(_field.transform.position.z, Is.LessThan(-0.1f),
                "كاميرا الشخص الثالث خلف القائد.");
        }

        [Test]
        public void Field_SteepPitch_KeepsCameraAboveGround()
        {
            _field.SetPitch(500f); // خارج المدى → يُقصّ إلى 80
            _field.PlaceAt(Vector3.zero);

            Assert.That(_field.transform.position.y, Is.GreaterThan(0f),
                "زاوية متطرفة لا يجب أن تدفن الكاميرا تحت الأرض.");
        }

        [Test]
        public void Field_GroundProvider_IsUsed()
        {
            _field.SetGroundProvider(new FakeGround(250f));
            _field.PlaceAt(new Vector3(100f, 0f, 100f));

            Assert.That(_field.Pivot.y, Is.EqualTo(250f).Within(0.01f),
                "الكاميرا الميدانية تلتصق بالأرض.");
        }

        [Test]
        public void Field_MovementEventFires()
        {
            bool fired = false;
            _field.Moved += _ => fired = true;

            _field.PlaceAt(new Vector3(10f, 0f, 10f));

            Assert.IsTrue(fired);
        }

        [Test]
        public void Field_FollowTarget_IsUsed()
        {
            var target = new GameObject("Leader").transform;
            target.position = new Vector3(500f, 0f, 500f);

            try
            {
                _field.FollowTarget = target;
                Assert.That(_field.FollowTarget, Is.SameAs(target));
            }
            finally
            {
                Object.DestroyImmediate(target.gameObject);
            }
        }

        // ── إعادة التمركز عند Floating Origin ──

        [Test]
        public void FloatingOriginShift_MovesRtsFocus()
        {
            var bridge = new FakeBridge();
            _rts.BindOrigin(bridge);

            _rts.FocusOn(new Vector3(100f, 0f, 100f));
            _rts.ApplyImmediate();

            bridge.Raise(new Vector3(50f, 0f, 0f));

            // البؤرة المطلوبة تُزاح عكسيًا بمقدار الإزاحة (100 − 50 = 50)
            Assert.That(_rts.DesiredFocus.x, Is.EqualTo(50f).Within(0.01f),
                "البؤرة تُزاح عكسيًا لتبقى فوق نفس النقطة الأرضية.");
        }

        [Test]
        public void FloatingOriginShift_MovesFieldPivot()
        {
            var bridge = new FakeBridge();
            _field.BindOrigin(bridge);

            _field.PlaceAt(new Vector3(200f, 0f, 0f));

            bridge.Raise(new Vector3(100f, 0f, 0f));

            // الهدف: المحتوى (WorldRoot) تحرك −100، والقائد يجب أن يتزحزح مثل المحتوى
            Assert.That(_field.Pivot.x, Is.EqualTo(100f).Within(0.01f),
                "القائد جزء من المحتوى — يتحرك مع الإزاحة لا ضدها.");
        }

        [Test]
        public void ModeNames_AreArabic()
        {
            Assert.That(CameraModeController.ModeAr(CameraModeController.Mode.Rts), Is.EqualTo("الاستراتيجية"));
            Assert.That(CameraModeController.ModeAr(CameraModeController.Mode.Field), Is.EqualTo("الميدانية"));
        }

        private sealed class FakeGround : FieldCameraRig.IGroundProvider
        {
            private readonly float _height;
            public FakeGround(float height) => _height = height;
            public float SampleHeight(float eastMeters, float northMeters) => _height;
        }

        private sealed class FakeBridge : MapOriginBridge
        {
            private System.Action<Vector3> _handler;

            public void Subscribe(System.Action<Vector3> onShift) => _handler += onShift;
            public void Unsubscribe(System.Action<Vector3> onShift) => _handler -= onShift;
            public void Raise(Vector3 shift) => _handler?.Invoke(shift);
        }
    }
}
