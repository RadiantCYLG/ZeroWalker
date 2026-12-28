namespace ZeroWalker.Core.Rules
{
    /// <summary>
    /// 通用冷却/持续计时器。纯逻辑，不依赖 UnityEngine，可单独测试。
    /// 初始化时视为已结束（Remaining 为 0、IsReady 为 true）。
    /// </summary>
    public sealed class CooldownTimer
    {
        private float _duration;
        private float _remaining;

        /// <summary>总时长（秒）。</summary>
        public float Duration
        {
            get { return _duration; }
        }

        /// <summary>剩余时间（秒），0 表示已结束。</summary>
        public float Remaining
        {
            get { return _remaining; }
        }

        /// <summary>是否已经结束（可用）。</summary>
        public bool IsReady
        {
            get { return _remaining <= 0f; }
        }

        public void Configure(float duration)
        {
            _duration = duration < 0f ? 0f : duration;
        }

        public void Start()
        {
            _remaining = _duration;
        }

        public void Reset()
        {
            _remaining = 0f;
        }

        public void Tick(float deltaSeconds)
        {
            if (_remaining <= 0f)
            {
                return;
            }

            _remaining -= deltaSeconds < 0f ? 0f : deltaSeconds;
            if (_remaining < 0f)
            {
                _remaining = 0f;
            }
        }
    }
}
