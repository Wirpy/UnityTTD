using System;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>The one way from the controls to the game.</summary>
    public partial class GameRunner
    {
        /// <summary>The company this player runs.</summary>
        private int localCompany;

        private Company MyCompany => simulation.Companies[localCompany];

        /// <summary>
        /// Does what the player asked. Anything that changes the game has to come through here.
        /// Use what "done" is given rather than assuming the change is there on the next line:
        /// in a game over the network it happens a little later.
        /// </summary>
        private void Do(Command command, Action<CommandResult> done = null)
        {
            if (session != null)
            {
                session.Do(command, done);
                return;
            }
            command.Company = localCompany;
            var result = simulation.Execute(command);
            done?.Invoke(result);
        }
    }
}
