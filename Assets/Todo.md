- Make story vertical slice of the first boss battle 
- Station keeping
- Basic enemy AI
- Text typer utility
- Quest status

- Fix guns shooting at missile spawn with no line of sight
- Fix missile explosion happening on destruction.
- Lasers

- Distance, velocity, name, relitive velocity dots on the indicator


- Placement tools https://www.youtube.com/watch?v=Ww12q6HsmJA&t=1476s
- Atmosphere
- Clouds
- Rentry
- Heightmap
- Camera heightmaps
- Triangle screen space to cull if screen space = 0 then cull if screen space bigger the 100px then recurse, replaces distance function.

Other
- Projectile knockback
- Add a collider to the explosion and add a damager script for splash damage.
- Add diffrence bool to color blindness
- Distant object system
- Batched raycast
- Multithreader Physics.BakeMesh
- Shatterer, deformation
- Gun main thruster for orion drive
- Thruster dynamic mesh like waterfall mod, with reflection for dust


better normaization for cube sphere.
		Vector2 circle;
		circle.x = square.x * Mathf.Sqrt(1f - square.y * square.y * 0.5f);
		circle.y = square.y * Mathf.Sqrt(1f - square.x * square.x * 0.5f);

		float x2 = v.x * v.x;
		float y2 = v.y * v.y;
		float z2 = v.z * v.z;
		Vector3 s;
		s.x = v.x * Mathf.Sqrt(1f - y2 / 2f - z2 / 2f + y2 * z2 / 3f);
		s.y = v.y * Mathf.Sqrt(1f - x2 / 2f - z2 / 2f + x2 * z2 / 3f);
		s.z = v.z * Mathf.Sqrt(1f - x2 / 2f - y2 / 2f + x2 * y2 / 3f);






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