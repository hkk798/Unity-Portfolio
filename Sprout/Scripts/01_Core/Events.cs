namespace Game.Core
{
    public readonly struct PlayerHpChanged
    {
        public readonly float Current, Max;
        public PlayerHpChanged(float current, float max) { Current = current; Max = max; }
    }

    public readonly struct PlayerGoldChanged
    {
        public readonly int Current;
        public PlayerGoldChanged(int current) { Current = current; }
    }

    public readonly struct PlayerLevelUp
    {
        public readonly int NewLevel;
        public PlayerLevelUp(int newLevel) { NewLevel = newLevel; }
    }
}
