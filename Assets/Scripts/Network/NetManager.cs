using UnityEngine;
using Mirror;

namespace Decel
{
    public class NetManager : NetworkManager
    {
        //start stop server
        //create vessel message
        //pass in selection data
        //spawn a fleet
        //team managment
        //spawn missles
        //interpelation?

        //spawn bullets
        //delete player and fleet=
        //end match
        //control win ui?
        //control chat brodcasts?

        public override void OnStartServer()
        {
            base.OnStartServer();
        }

        public override void OnStopServer()
        {
            base.OnStopServer();
        }

        public override void OnClientConnect()
        {
            base.OnClientConnect();
        }

        public override void OnClientDisconnect()
        {
            base.OnClientDisconnect();
        }


        public void StartConnection()
        {

        }

        public void StopConnection()
        {

        }


        //         public override void OnStartServer()
        // {
        //     base.OnStartServer();

        //     NetworkServer.RegisterHandler<CreateVesselMessage>(OnCreateVessel);
        // }

        // public override void OnClientConnect()
        // {
        //     base.OnClientConnect();

        //     // CreateVesselMessage vesselMessage = new CreateVesselMessage
        //     // {
        //     //     vesselName = "Vessel name",
        //     //     team = 0,
        //     //     type = 0
        //     // };

        //     // NetworkClient.Send(vesselMessage);
        // }

        // private void OnCreateVessel(NetworkConnectionToClient client, CreateVesselMessage message)
        // {
        //     var vesselObject = Instantiate(playerPrefab);

        //     Vessel vessel = vesselObject.GetComponent<Vessel>();
        //     vessel.vesselName = message.vesselName;
        //     vessel.team = message.team;
        //     vessel.type = message.type;

        //     vesselObject.transform.position = startPositions[vessel.team].position;
        //     NetworkServer.AddPlayerForConnection(client, vesselObject);
        // }

        // public void StartConnection()
        // {
        //     try
        //     {
        //         StartHost();
        //         Debug.Log("Start Host");
        //     }
        //     catch (Exception)
        //     {
        //         StartClient();
        //         Debug.Log("Start Client");
        //     }
        // }

        // public void StopConnection()
        // {
        //     if (NetworkServer.active && NetworkClient.isConnected)
        //     {
        //         StopHost();
        //         Debug.Log("Stop Host");
        //     }
        //     else if (NetworkClient.isConnected)
        //     {
        //         StopClient();
        //         Debug.Log("Stop Client");
        //     }
        // }

        // public override void OnApplicationQuit()
        // {
        //     StopConnection();
        // }

        // public struct CreateVesselMessage : NetworkMessage
        // {
        //     public string vesselName;
        //     public int team;
        //     public int type;
        // }
    }
}