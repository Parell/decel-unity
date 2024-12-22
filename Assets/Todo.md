- Projectile knockback
- Add a collider to the explosion and add a damager script for splash damage.

- Fix guns shooting at missile spawn with no line of sight
- Fix missile explosion happening on destruction.

- Lasers
- Distance, velocity, name, relitive velocity dots on the indicator

- Text typer utility
- Quest status

- Placement tools https://www.youtube.com/watch?v=Ww12q6HsmJA&t=1476s
- Atmosphere
- Clouds
- Rentry
- Heightmap
- Camera heightmaps
- Update Icosphere when 100m change from last update
- Triangle screen space to cull if screen space = 0 then cull if screen space bigger the 100px then recurse, replaces distance function.
- Let simulating take steps and slowly iterate.
- Frustum & backface culling

float ScreenSpaceArea(Vector3 v1, Vector3 v2, Vector3 v3)
{
    return Mathf.Abs(
        (v1.x * (v2.y - v3.y) +
         v2.x * (v3.y - v1.y) +
         v3.x * (v1.y - v2.y)) * 0.5f);
}
--------------------------------------------------------------------------------------------
Bounds bounds = new Bounds(vertex1, Vector3.zero);
bounds.Encapsulate(vertex2);
bounds.Encapsulate(vertex3);

Plane[] frustumPlanes = GeometryUtility.CalculateFrustumPlanes(Camera.main);
bool isInFrustum = GeometryUtility.TestPlanesAABB(frustumPlanes, bounds);
--------------------------------------------------------------------------------------------

Vector3 normal = Vector3.Cross(vertex2 - vertex1, vertex3 - vertex1).normalized;
Vector3 cameraDirection = (Camera.main.transform.position - vertex1).normalized;
bool isBackface = Vector3.Dot(normal, cameraDirection) < 0;a

- Station keeping
- Basic enemy AI

Other
- Add diffrence bool to color blindness
- Distant object system
- Batched raycast
- Multithreader Physics.BakeMesh
- Shatterer, deformation
- Gun main thruster for orion drive
- Thruster dynamic mesh like waterfall mod, with reflection for dust

The Idea: Old arastocracies where all humans are dead but still the fighting continues. Linear mission based.
            
The ship lays in a launch tower dust passes over the moon.
"Welcome to Noar... Leader is dead... Capture Noar at all costs"
Ship begines to activate
krackle noise
"The _______ company sees your worth planetary manager unit"
"We welcome you to the drafting process"
[Game starts ]
[Tutorial ]
"Congradulations, you have passed your evaluation"
"Redirecting you to the nearest battle feild... Redirecting... Redirecting"
"Enemy found, Old king guard, establishing communications..."
krackle noise
"Why do you wake me..."
"Hello enemy, the ______ company wishes to eradicate you, thank you for your time."
"A fight, how point less, sigh"
...
...
...
"The ______ company wishes to congradulate you." krackle noise "Good kill pilot, 
Executing extended operation life... powering down"
72 years later
"The _______ company sees your worth planetary manager unit"

You will keep killing and time will keep passing, I'll have to keep changing the scenes based on the year.
The last mission will be to destroy the operations station far from the sun / where the voice comes from, 
maybe thats were the rampancy comes from.

Use silence, shapes of missles, thruster boosts, gun play, sacarfice, defence.

Mission idea: Your OS is on a moon on the solar system and an enemy is attacking, you have to defend the server or the data moshing will intensify till you die.

Navstar is the company that made you.