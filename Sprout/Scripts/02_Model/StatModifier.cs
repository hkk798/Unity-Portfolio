namespace Game.Model
{
    /// <summary>
    /// 属性修饰器 = 一条加成。
    /// 最终值 = (基础值 + ΣAdd) × (1 + ΣMul)
    /// </summary>
    public readonly struct StatModifier
    {
        public readonly StatType Stat;
        public readonly float    Add;   // 加法区
        public readonly float    Mul;   // 乘法区（0.15 表示 +15%）

        public StatModifier(StatType stat, float add = 0f, float mul = 0f)
        {
            Stat = stat; Add = add; Mul = mul;
        }
        public override string ToString() => $"({Stat}: +{Add}, ×{1f + Mul})";
   
    }
}
