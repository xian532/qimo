using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 通用对象池。取出时强制重置状态，归还走统一入口。
    /// 适用于敌人、投射物、特效等高频创建销毁对象。
    /// </summary>
    // 注意：不可声明为 sealed —— 池化对象（EnemyActor 等）需要 override 重置钩子。
    // @trace MECH-019
    public class PooledObject : MonoBehaviour
    {
        /// <summary>由池在取出时调用，用于重置速度、计时器、碰撞等残留状态。</summary>
        public virtual void OnTakeFromPool() { }

        /// <summary>由池在归还时调用。</summary>
        public virtual void OnReturnToPool() { }
    }

    /// <summary>
    /// 简易对象池：基于 List 的栈式复用，避免 Instantiate/Destroy 造成的 GC 尖峰。
    /// </summary>
    // @trace MECH-019
    public sealed class SimpleObjectPool : MonoBehaviour
    {
        [SerializeField] private int _defaultCapacity = 32;
        [SerializeField] private int _maxSize = 256;

        private readonly Stack<PooledObject> _idle = new Stack<PooledObject>();
        private readonly HashSet<PooledObject> _active = new HashSet<PooledObject>();
        private PooledObject _prefab;

        public int ActiveCount => _active.Count;
        public int IdleCount => _idle.Count;
        public PooledObject NextIdle => _idle.Count > 0 ? _idle.Peek() : null;

        public void Configure(PooledObject prefab)
        {
            _prefab = prefab;
            Prewarm();
        }

        /// <summary>预热：提前实例化若干个闲置对象，避免开波瞬间的 Instantiate 卡顿。</summary>
        private void Prewarm()
        {
            if (_prefab == null) return;

            int target = Mathf.Clamp(_defaultCapacity, 0, _maxSize);
            for (int i = _idle.Count; i < target; i++)
            {
                var instance = Instantiate(_prefab, _prefab.transform.position, _prefab.transform.rotation, transform);
                instance.gameObject.SetActive(false);
                _idle.Push(instance);
            }
        }

        public PooledObject Get(Vector3 position, Quaternion rotation)
        {
            if (_prefab == null)
            {
                Debug.LogError("[SimpleObjectPool] prefab is not configured.");
                return null;
            }

            PooledObject instance;
            if (_idle.Count > 0)
            {
                instance = _idle.Pop();
                instance.transform.SetPositionAndRotation(position, rotation);
            }
            else
            {
                instance = Instantiate(_prefab, position, rotation, transform);
            }

            // 关键：取出时强制激活并重置状态，避免带上一次的残留（幽灵敌人/穿模弹道）。
            instance.gameObject.SetActive(true);
            instance.OnTakeFromPool();
            _active.Add(instance);
            return instance;
        }

        public void Release(PooledObject instance)
        {
            if (instance == null) return;
            if (!_active.Remove(instance)) return;

            instance.OnReturnToPool();
            instance.gameObject.SetActive(false);

            if (_idle.Count < _maxSize)
            {
                _idle.Push(instance);
            }
            else
            {
                Destroy(instance.gameObject);
            }
        }

        public void ReleaseAll()
        {
            var snapshot = new List<PooledObject>(_active);
            foreach (var item in snapshot)
            {
                Release(item);
            }
        }
    }
}
