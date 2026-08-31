using System;
using UnityEngine;

public class PlayerUI: MonoBehaviour
{
    void OnEnable()
    {
        PlayerHealth.OnHealthChanged += UpdateHealthUI;

    }
    void OnDisable()
    {
        PlayerHealth.OnHealthChanged -= UpdateHealthUI;

    }
    private void UpdateHealthUI(int newHealth)
    {
        if(newHealth<=0){
            Debug.Log("Game Over Screen Displayed");
        }else if(newHealth<=30){
            Debug.Log("Red Vigneette enabled");
        }
        Debug.Log("health:"+newHealth);


    }
}