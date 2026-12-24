using Spine;
using Spine.Unity;
using UnityEngine;
using ZeroWalker.Core.Model;
using ZeroWalker.Framework.Content;
using ZeroWalker.VFX;

namespace ZeroWalker.Player
{
    /// <summary>
    /// 枪口定位点。
    /// 直接读取 Spine 骨骼（默认 "F_Muzzle"）的世界坐标，保证子弹总是从枪口射出，
    /// 无论角色处于哪个动作、朝向哪边。骨骼名来自 Content/data/assets.json，
    /// 兜底偏移来自 Content/data/muzzle.json。
    /// 火光由 PlayerController.Fired 事件驱动，控制器不直接调用这里的表现方法。
    ///
    /// 射击时枪口可以跟着准星抬/压：<see cref="SetAim"/> 传入世界方向后，
    /// 会在 Spine 把动画摆好之后（UpdateLocal）把持有武器的骨骼绕关节转过去，
    /// 枪口坐标也随之绕同一个关节旋转，子弹仍然从枪管尖端射出。
    /// </summary>
    [DisallowMultipleComponent]
    public class MuzzlePoint : MonoBehaviour
    {
        [Header("引用")]
        [SerializeField] private SkeletonAnimation skeletonAnimation;

        [Header("枪口火光")]
        [SerializeField] private SpriteFlash flash;
        [Tooltip("可选的第二层光晕；留空则只有星芒层")]
        [SerializeField] private SpriteFlash glowFlash;

        private Bone _bone;
        private Bone _aimBone;
        private float _muzzleRestRotation;
        private PlayerController _controller;

        /// <summary>枪口相对「不动时」的偏转（世界角度，度）。0 = 平射。</summary>
        private float _aimDelta;

        /// <summary>是否正在射击（由 PlayerAttackState 每帧设置）。</summary>
        private bool _aiming;

        /// <summary>枪口可调数值（来自 Content/data/muzzle.json）。</summary>
        private MuzzleTuning Tuning
        {
            get { return ContentLoader.Current.muzzle; }
        }

        /// <summary>枪口骨骼名（来自 Content/data/assets.json）。</summary>
        private static string MuzzleBoneName
        {
            get { return ContentLoader.Current.assets.spine.muzzleBone; }
        }

        /// <summary>瞄准时带枪的骨骼名（来自 Content/data/assets.json）。</summary>
        private static string AimBoneName
        {
            get { return ContentLoader.Current.assets.spine.aimBone; }
        }

        /// <summary>枪口的世界坐标。射击瞄准时会围绕关节转到枪管实际指的方向。</summary>
        public Vector3 WorldPosition
        {
            get
            {
                if (skeletonAnimation == null) return transform.position;

                EnsureBones();

                if (_bone != null && _aiming && Mathf.Abs(_aimDelta) > 0.01f && _aimBone != null)
                {
                    // 枪管是刚体：枪口点绕同一个关节转同样的角度
                    var pivot = ToWorld(_aimBone.WorldX, _aimBone.WorldY);
                    var rest = ToWorld(_bone.WorldX, _bone.WorldY);
                    var offset = new Vector2(rest.x - pivot.x, rest.y - pivot.y);
                    var rotated = Rotate(offset, _aimDelta);
                    return new Vector3(pivot.x + rotated.x, pivot.y + rotated.y, rest.z);
                }

                if (_bone != null)
                    return ToWorld(_bone.WorldX, _bone.WorldY);

                return skeletonAnimation.transform.TransformPoint(Tuning.fallbackOffset.ToVector3());
            }
        }

        /// <summary>
        /// 把枪口转向世界方向 <paramref name="worldDirection"/>（长度不必为 1）。
        /// 每帧由攻击状态调用；方向是 AimDirection（未限制角度时可能朝上/朝下），这里只算相对水平方向的偏转。
        /// </summary>
        public void SetAim(Vector2 worldDirection)
        {
            if (worldDirection.sqrMagnitude < 0.000001f)
            {
                ClearAim();
                return;
            }

            var restAngle = _controller != null && _controller.Facing < 0 ? 180f : 0f;
            var aimAngle = Mathf.Atan2(worldDirection.y, worldDirection.x) * Mathf.Rad2Deg;

            _aimDelta = Mathf.DeltaAngle(restAngle, aimAngle);
            _aiming = true;
        }

        /// <summary>停止跟随准星：枪口回到动画自然摆出的位置。</summary>
        public void ClearAim()
        {
            _aimDelta = 0f;
            _aiming = false;
        }

        private void Awake()
        {
            if (skeletonAnimation == null)
                skeletonAnimation = GetComponentInChildren<SkeletonAnimation>();
        }

        private void Start()
        {
            if (glowFlash != null)
                glowFlash.UseProfile(ContentLoader.Current.effects.muzzleGlowFlash);
        }

        private void OnEnable()
        {
            _controller = GetComponentInParent<PlayerController>();
            if (_controller != null) _controller.Fired += HandleFired;

            // UpdateLocal：动画已经摆好、世界坐标还没解算。在这里改局部旋转不会跟动画打架。
            if (skeletonAnimation != null) skeletonAnimation.UpdateLocal += HandleUpdateLocal;
        }

        private void OnDisable()
        {
            if (_controller != null) _controller.Fired -= HandleFired;
            _controller = null;

            if (skeletonAnimation != null) skeletonAnimation.UpdateLocal -= HandleUpdateLocal;

            ClearAim();
        }

        /// <summary>有人开枪了：在枪口闪一次火光（颜色随子弹走）。</summary>
        private void HandleFired(int facing, Color tint)
        {
            PlayFlash(facing, tint);
        }

        /// <summary>在枪口播放一次火光（使用火光自身的颜色）。</summary>
        public void PlayFlash(int facing)
        {
            PlayFlash(facing, Color.white);
        }

        /// <summary>在枪口播放一次火光，并乘上指定着色（特殊子弹使用自己的颜色）。</summary>
        public void PlayFlash(int facing, Color tint)
        {
            var position = WorldPosition;
            PlayLayer(flash, position, tint);
            PlayLayer(glowFlash, position, tint);
        }

        private static void PlayLayer(SpriteFlash layer, Vector3 position, Color tint)
        {
            if (layer == null) return;

            layer.transform.position = position;
            layer.transform.localScale = Vector3.one * Mathf.Abs(layer.transform.localScale.x);
            layer.Play(tint);
        }

        /// <summary>
        /// 每帧动画摆好之后调用：把枪口骨骼（和持枪骨骼）按瞄准角度转过去。
        /// 持枪骨骼每帧都会被动画重新写回关键帧值，所以这里是「加一个偏转」，不会累积。
        /// </summary>
        private void HandleUpdateLocal(ISkeletonAnimation animated)
        {
            EnsureBones();
            if (_bone == null) return;

            var localDelta = _aiming ? _aimDelta * MirrorSign : 0f;

            // 枪口骨骼没有动画、也没有插槽，这里显式每帧写一次，停下时自然回到 setup 角度
            _bone.Rotation = _muzzleRestRotation + localDelta;

            // 持枪骨骼叠加偏转：动画值 + 偏转
            if (_aiming && _aimBone != null)
                _aimBone.Rotation += localDelta;
        }

        private void LateUpdate()
        {
            // 火光存活期间跟随枪口，避免角色移动时火光掉队
            if (flash != null && flash.IsPlaying)
                flash.transform.position = WorldPosition;
            if (glowFlash != null && glowFlash.IsPlaying)
                glowFlash.transform.position = WorldPosition;
        }

        private void EnsureBones()
        {
            if (_bone != null || skeletonAnimation == null) return;

            var skeleton = skeletonAnimation.Skeleton;
            if (skeleton == null) return;

            _bone = skeleton.FindBone(MuzzleBoneName);
            if (_bone == null) return;

            _muzzleRestRotation = _bone.Data.Rotation;
            _aimBone = skeleton.FindBone(AimBoneName);
            if (_aimBone == null)
                Debug.LogError("[Muzzle] 骨架里找不到瞄准骨骼 \"" + AimBoneName + "\"（assets.json 的 aimBone），枪口不会跟随准星");
        }

        /// <summary>角色整体左右翻转时，骨骼空间的旋转方向也反号。</summary>
        private float MirrorSign
        {
            get
            {
                if (skeletonAnimation == null) return 1f;
                return skeletonAnimation.transform.lossyScale.x < 0f ? -1f : 1f;
            }
        }

        private Vector3 ToWorld(float skeletonX, float skeletonY)
        {
            return skeletonAnimation.transform.TransformPoint(new Vector3(skeletonX, skeletonY, 0f));
        }

        private static Vector2 Rotate(Vector2 v, float degrees)
        {
            var radians = degrees * Mathf.Deg2Rad;
            var cos = Mathf.Cos(radians);
            var sin = Mathf.Sin(radians);
            return new Vector2(v.x * cos - v.y * sin, v.x * sin + v.y * cos);
        }
    }
}
