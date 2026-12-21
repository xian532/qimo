using System;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 统一伤害结算入口。
    /// 公式：final = max(1, (base × subjectRatio + flat) × comboMultiplier − defense)
    /// 所有伤害必须经过此处，保证钳制与取整口径唯一。
    /// </summary>
    // @trace NUM-001
    public static class DamageResolver
    {
        public const int MinimumDamage = 1;

        /// <summary>
        /// 计算最终伤害。defense 高于攻击导致负值时钳制到 MinimumDamage。
        /// </summary>
        public static int Resolve(float baseValue, float subjectRatio, float flat, float comboMultiplier, float defense)
        {
            float raw = (baseValue * subjectRatio + flat) * comboMultiplier - defense;
            return Mathf.Max(MinimumDamage, Mathf.RoundToInt(raw));
        }

        /// <summary>
        /// 溅射伤害：中心满伤，边缘按距离线性衰减到 fallbackRatio。
        /// </summary>
        public static int ResolveSplash(float baseValue, float subjectRatio, float flat, float comboMultiplier,
            float defense, float distance, float splashRadius, float fallbackRatio)
        {
            float ratio = splashRadius <= 0f ? 1f : 1f - (distance / splashRadius);
            ratio = Mathf.Clamp(ratio, fallbackRatio, 1f);
            return Resolve(baseValue * ratio, subjectRatio, flat, comboMultiplier, defense);
        }

        /// <summary>
        /// 护甲减伤后的实际承伤比例，供守望光环一类的百分比减益复用。
        /// </summary>
        public static float DefenseFactor(float defense)
        {
            return Mathf.Clamp01(1f - Mathf.Max(0f, defense) / 200f);
        }
    }
}
