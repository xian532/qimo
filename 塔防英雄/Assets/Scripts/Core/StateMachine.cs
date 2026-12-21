using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 通用状态机：枚举 + 转移表，不使用散落的 if/else。
    /// 终态受保护，死亡后不可被覆盖。
    /// </summary>
    // @trace MECH-011, MECH-020
    public sealed class StateMachine<TState> where TState : struct, Enum
    {
        private readonly HashSet<TState> _terminalStates;
        private TState _current;

        public event Action<TState, TState> StateChanged;

        public TState Current => _current;
        public TState Previous { get; private set; }

        public StateMachine(TState initial, params TState[] terminalStates)
        {
            _current = initial;
            _terminalStates = new HashSet<TState>(terminalStates);
        }

        public bool Is(TState state) => _current.Equals(state);

        /// <summary>尝试转移。返回是否真的发生了转移，调用方据此决定播放表现。</summary>
        public bool TryChange(TState next)
        {
            if (_current.Equals(next)) return false;
            if (_terminalStates.Contains(_current)) return false;

            TState prev = _current;
            _current = next;
            Previous = prev;
            StateChanged?.Invoke(prev, next);
            return true;
        }

        /// <summary>
        /// 强制复位到指定状态，绕过终态保护。
        /// 仅用于「上一条命已经彻底结束、需要重新开始」的场景：
        /// 对象池取出复用（敌人重生）与角色复活（英雄重生）。
        /// 普通状态转移仍必须走 <see cref="TryChange"/>，避免绕过状态表约束。
        /// </summary>
        public bool Reset(TState next)
        {
            if (_current.Equals(next)) return false;

            TState prev = _current;
            _current = next;
            Previous = prev;
            StateChanged?.Invoke(prev, next);
            return true;
        }

        public bool IsTerminal(TState state) => _terminalStates.Contains(state);
    }

    /// <summary>敌人 AI 状态，与策划案 M-11 的状态表一一对应。</summary>
    // @trace MECH-011
    public enum EnemyState
    {
        /// <summary>沿路径巡逻推进。</summary>
        Patrol,
        /// <summary>脱离路径追击英雄。</summary>
        Chasing,
        /// <summary>低血量退向出生点。</summary>
        Fleeing,
        /// <summary>攻击范围内的塔或英雄。</summary>
        Attacking,
        /// <summary>终态：死亡。</summary>
        Dead
    }
}
