using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Кнопка меню: загрузить сцену, перезапустить текущую или выйти из игры.
// Вешается на объект с Button, действие выбирается в Inspector.
[RequireComponent(typeof(Button))]
public class SceneButton : MonoBehaviour
{
    public enum Kind
    {
        LoadScene,      // загрузить сцену sceneName
        RestartScene,   // начать текущую сцену заново
        Quit            // выйти из игры
    }

    public Kind action = Kind.LoadScene;
    [Tooltip("Имя сцены для LoadScene (из Build Profiles → Scene List)")]
    public string sceneName = "Game";

    void Awake()
    {
        GetComponent<Button>().onClick.AddListener(Click);
    }

    public void Click()
    {
        // на случай, если нажали из паузы или замедления
        Time.timeScale = 1f;
        CameraCloseFade.ForceOpaque = false;
        switch (action)
        {
            case Kind.LoadScene:
                LoadingScreen.Load(sceneName);
                break;
            case Kind.RestartScene:
                LoadingScreen.Load(SceneManager.GetActiveScene().buildIndex);
                break;
            case Kind.Quit:
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
                break;
        }
    }
}
