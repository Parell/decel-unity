# About Decel

**Defeat the enemies to win.** Simple and allows for multiplayer. Nbody orbital mechanics "no patched conics". Combat will be similar to Children of a dead earth but more reliant on skill and piloting. Large but simple scope; a world, weapons, and a way to get around. There is also a story component being developed to work alongside the space combat theme.

---
<!-- - AI move to position(relitive, long distances, hovering) decided by mission and dialouge controllers, Engage is intercept but with an offset on the target position behind or infront of target, evade is just turning and burning away from target or 'random' burn directions. -->
<!-- - Mission zones spawn ships -->
- Physics based destruction, Input a mesh(Non-intersecting and closed) and run prefracture on the peices save to mesh directory(clear directory when deleted). Fractures have StructureNode scripts on them to do ajacency search, hp and local weight calculations. Search done by Structure controller. StructureNodes can have prefractures of there own depending on performance. On structure node release (hp equals 0) then run the Unfreeze Fragmant script, remove collision logic and move to a IDamagable model on health change + collision ender. On StructureNode relaese then the scaled space mesh of the structure and released fragments needs to be updated and or combined mesh generated. Only show the structure after the first release has occured.
- Clean up unnecessary scripts in OpenFracture.
- Scatter a ton of missions around the solar system, asteroid spawners, stations, floating cities, oneil cylinder fleet. 
<!-- ---
- Thruster allocation returns throttles and applies it to thruster effects
- Thruster effect
- projector for objects in scaled space that dont need a celestial shadow cast, large vessels, stations, and debris, and anytime a local object needs a shadow on a scaled object -->
<!-- - Volumetric atmosphere with noisy look https://www.youtube.com/watch?v=DxfEbulyFcY https://www.youtube.com/watch?v=OCZTVpfMSys -->
---
<!-- **Maybe**
- Dialouge shows up above ships so you have to be close to them if you want to talk, meaning talking happens before or after combat, and the enime will try to show you messages by leaving messages.
- Dialouge noise 'static talking effect'
- Indicators screen space canvas fix, enimies (red)
- Positions of interest are on your targeter and put an reference frame indicator on you screen + looks like plus sign.
- HudManager gets weapons and make a indicator target for linear guns
- Orbital predictions
- Make railgun feel like mac cannons instakill terrible accuracy
- Shrapnel, and explosion
- IsEclipsed ray cast check on exposer manager
- Place texture quad with shrapnel effect on bullet hit
- Clouds use billboards (multiable angles, billboard always faces render direction, interpelate between textures, noisy) and have an extra quad that you can use to create god rays
- Make my own lighting system for up local space, use camera to make 4 depth cascades and then 4k or 8k and kawase blur / sofening and anti-aliasing with upscale need 30% increase in resolution
- GT7 tonemapping for better coloring
- Grain effect, may be effected by pixelate and might not work well. https://github.com/Unity-Technologies/PostProcessing/blob/v2/PostProcessing/Runtime/Effects/Grain.cs -->

<!-- # Story

Pollution: high biological contamination

Searching for solutions...

Exterminate biologicals

Pilot Persona System

Select a suitable pilot...

(Enter Name)

(Names list out)

Pilot Persona Found: Name

Starting Pilot Persona Simulation

FOR THE WEAK MASTERS

I'LL STEAL MY ENIMIES SKY

THEY BUILD MACHINES OF WAR TO STOP ME

THEY POLUTED THEIR WORLD FOR NOTHING

NOW...

THEY MUST LEAVE

Ahh, It seems my enmey has a low tech levels, slower ships weaker bombs, interesting only short distance communications, 

with how high there space presence is its astounding they even comunicate at all, Lets see how they react to my presense, 

lets find a ship and if they signal back we can attempt to comunicate and gather information.

What are the controls for this thing?

AI: WASDRFQE,SPACE,LEFTCLICK,RIGHTCLICK,SHIFT,ALT,ALT+SCROLL,SCROLL

Ow so you can turn and click to turn the vehicle!

Ideas: No long range comunications, message boards with flashing lights with meaning like morse code, close range radio 1km. -->