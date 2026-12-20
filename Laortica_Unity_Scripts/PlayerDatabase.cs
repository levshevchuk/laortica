using System.Collections.Generic;
using UnityEngine;

public class PlayerDatabase : MonoBehaviour
{
    public const int BottomSlotsCount = 10;
    public const int DefaultMaxHp = 1000;
    public const int DefaultBareHandsDamage = 10;
    public const int DefaultStar = 1;

    [System.Serializable]
    public class CharacterData
    {
        public string heroName;
        public Sprite visual;
        public int star = DefaultStar;
        public int maxHp = DefaultMaxHp;
        public int bareHandsDamage = DefaultBareHandsDamage;
        public string[] bottomInventory = new string[BottomSlotsCount];
    }

    public List<CharacterData> characters = new List<CharacterData>();
    public int selectedIndex = 0;
    public int currentHp = DefaultMaxHp;
    public int equippedWeaponDamage = 0;

    public int GetTotalDamage()
    {
        CharacterData hero = GetActiveCharacter();
        if (hero == null) return 0;
        return hero.bareHandsDamage + equippedWeaponDamage;
    }

    // Heals up to the active hero's max HP.
    public void Heal(int amount)
    {
        if (amount <= 0) return;
        CharacterData hero = GetActiveCharacter();
        int max = hero != null ? hero.maxHp : DefaultMaxHp;
        currentHp = Mathf.Min(max, currentHp + amount);
    }

    public int GetBareHandsDamage()
    {
        CharacterData hero = GetActiveCharacter();
        return hero != null ? hero.bareHandsDamage : DefaultBareHandsDamage;
    }

    // Damage from enemies (mobs call this). Never goes below 0.
    public void TakeDamage(int amount)
    {
        if (amount <= 0) return;
        currentHp = Mathf.Max(0, currentHp - amount);
    }

    public CharacterData GetActiveCharacter()
    {
        if (characters == null || characters.Count == 0) return null;
        selectedIndex = Mathf.Clamp(selectedIndex, 0, characters.Count - 1);
        return characters[selectedIndex];
    }

    public void BuildDefaultCharacters()
    {
        string[] names = { "Арден", "Кайрен", "Нео", "Зет", "Астра", "Поньо" };
        characters = new List<CharacterData>();

        foreach (string name in names)
        {
            CharacterData item = new CharacterData
            {
                heroName = name,
                star = DefaultStar,
                maxHp = DefaultMaxHp,
                bareHandsDamage = DefaultBareHandsDamage,
                bottomInventory = new string[BottomSlotsCount]
            };

            for (int i = 0; i < BottomSlotsCount; i++)
            {
                item.bottomInventory[i] = "";
            }

            characters.Add(item);
        }
    }

    void Reset()
    {
        BuildDefaultCharacters();
    }

    void Awake()
    {
        if (characters == null || characters.Count == 0)
        {
            BuildDefaultCharacters();
        }

        foreach (CharacterData item in characters)
        {
            if (item.bottomInventory == null || item.bottomInventory.Length != BottomSlotsCount)
            {
                item.bottomInventory = new string[BottomSlotsCount];
            }
        }

        CharacterData active = GetActiveCharacter();
        if (active != null)
        {
            currentHp = active.maxHp;
        }
    }
}
