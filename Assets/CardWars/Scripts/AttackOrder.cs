using UnityEngine;

public class AttackOrder
{
    public GameObject Root;
    public TroopInGame Attacker;
    public TroopInGame Target;
    public TroopDisplay Display;

    public int Slot;
    public int TargetSlot;
    public int Damage;

    public Vector3 HomePosition;

    public Transform PortalAttackPoint;
    public Portals PortalTarget;

    public LandLane Lane;
}