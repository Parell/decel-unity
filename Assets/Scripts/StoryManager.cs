using UnityEngine;

namespace Decel
{
    public class StoryManager : MonoBehaviour
    {
        //         You repeat till you finish objective, and given a new objective on the map, and the objective comes to you.

        //         Other villans like the main character, 'corpses in suits' all with crazy personallities and perspectives on the world and reactions, two twins and one twisted hero type.
        //         player should have a lock on his helmet release.


        // - Glimps of corpse in a suit
        // - Ship launch
        // - Into game
        // - Enemy approches you
        //         - Teaches you controls
        //         - You kill enemy

        public int progress;

        private void Start()
        {
            // Load mission data

            // 
        }

        private void NewGame()
        {
            // load cutscene and update dialouge system with UI and Text
            // Set up simulation of ships fighting in background 
            //Across the sea of space, the stars are other suns and you still squawnder it.
            // Fade in audio
            // corpse in a suit scene
            //If this is human I choose to be something else.
        }

        private void LaunchSequence()
        {
            // load cutscene data lock controls, till launched
            //
        }

        private void TutorialSequence()
        {
            // Pause simulation controls
            // Show camera controls
            // show movement controls
            // 
        }
    }
}
