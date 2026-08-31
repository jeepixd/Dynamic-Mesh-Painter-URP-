using System;
using UnityEngine;
public class GunShooter: MonoBehaviour
{
    public struct PaintHitResult{
        public bool ishit;


    }
    private void Update(){
        if(Input.GetMouseButtonDown(0)){
            Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
          
            if(Physics.Raycast(ray, out RaycastHit hit, 100f))
            {
                PlayerHealth health = hit.collider.GetComponent<PlayerHealth>();
                if(health != null){
                    health.TakeDamage(20);
                }
            }
            
        }
    }
}