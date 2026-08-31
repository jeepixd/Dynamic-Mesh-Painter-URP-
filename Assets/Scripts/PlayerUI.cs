using systems;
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
            Debug.log("Game Over Screen Displayed");
        }else if(newHealth<=30){
            Debug.log("Red Vigneette enabled");
        }
        Debug.Log("health:"+newHealth);


    }
}