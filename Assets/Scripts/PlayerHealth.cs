using System;
using UnityEngine;
public class PlayerHealth: MonoBehaviour{
    [SerializeField] private int maxHealth = 100;
    [SerializeField] private int dangerousHealthThreshold = 30;
    
 
    public enum HealthStatus
    {
        Heathly,
        Danger,
        Dead
    }
    public static event Action<int> OnHealthChanged;
    public int CurrentHealth{get; private set;}
    public HealthStatus Status {get; private set;}
    public static PlayerHealth Instance{get; private set;}
    private void Awake(){
        Instance = this;
        
        CurrentHealth = maxHealth;
        Status = HealthStatus.Heathly;   
    }
    public void TakeDamage(int damage){
        CurrentHealth -=damage;
        if(CurrentHealth<= 0)
        {
            Status =HealthStatus.Dead;
        }
        else if(CurrentHealth <= dangerousHealthThreshold){
            Status = HealthStatus.Danger;

        }
        
        OnHealthChanged?.Invoke(CurrentHealth);

    }



}