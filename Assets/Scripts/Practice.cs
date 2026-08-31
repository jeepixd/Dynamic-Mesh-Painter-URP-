/*using System;
using UnityEngine;

public class Practice : MonoBehaviour
{
    public enum PracticeState{
        Movement,
        Painting
    }
    public static event Action<PracticeState> OnPracticeStateChanged;
    OnPracticeStateChanged?.Invoke(CurrentState);

    public static Practice Instance{get; private set;}
    public PracticeState CurrentState{get; private set;}



    
}
public class Demo: MonoBehaviour{
    void OnEnable(){
        Practice.OnPracticeStateChanged += HandleStateChanged;
    }
    void OnDisable(){
        Practice.OnPracticeStateChanged -= HandleStateChanged;
    }
    void HandleStateChanged(Practice.PracticeState newState){
        if(newState== Practice.PracticeState.Painting)
        {
            //enable paint bruh disable player movement 
            
        }
    }
}
*/