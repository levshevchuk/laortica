using UnityEngine;

// Forest scripts (ForestItems, ForestMobs, MainMenuManager) use the name PlayerStats.
// It is the same player data as PlayerDatabase, so both worlds share one HP.
// Attach PlayerStats (not PlayerDatabase) to the player object. It is a PlayerDatabase too,
// so cave scripts that ask for a PlayerDatabase work with it.
public class PlayerStats : PlayerDatabase
{
    // Forest name for the current HP.
    public int currentHP
    {
        get { return currentHp; }
        set { currentHp = value; }
    }

    // Forest name for the max HP of the active hero.
    public int maxHP
    {
        get
        {
            CharacterData hero = GetActiveCharacter();
            return hero != null ? hero.maxHp : DefaultMaxHp;
        }
        set
        {
            CharacterData hero = GetActiveCharacter();
            if (hero != null) hero.maxHp = value;
        }
    }
}
