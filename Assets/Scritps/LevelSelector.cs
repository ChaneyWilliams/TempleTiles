using UnityEngine;
using System.Collections.Generic;
using UnityEngine.UI;
public class LevelSelector : MonoBehaviour
{

    Button[] buttons = new Button[0];
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        buttons = GetComponentsInChildren<Button>();
        for(int i = 0;  i < LivesCounter.instance.currentLevelIndex; i++)
        {
            buttons[i].interactable = true;
        }
    }
}
