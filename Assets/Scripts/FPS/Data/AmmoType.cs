namespace FPS.Systems
{
    public enum AmmoType
    {
        Rifle,
        Pistol,
        Shotgun
    }

    public enum HotbarSlotType
    {
        PrimaryWeapon = 0,   // Slot 1: broń główna
        SecondaryWeapon = 1, // Slot 2: broń podręczna
        MeleeWeapon = 2,     // Slot 3: broń do walki wręcz
        Equipment = 3,       // Slot 4: wyposażenie / akcja specjalna (np. pułapki)
        Extra = 4            // Slot 5: dodatkowy slot wyposażenia
    }
}
