# About Decel

**Defeat the enemies to win.** Simple and allows for multiplayer. Nbody orbital mechanics "no patched conics". Combat will be similar to Children of a dead earth but more reliant on skill and piloting. Large but simple scope; a world, weapons, and a way to get around. There is also a story component being developed to work alongside the space combat theme.

# Todo
- Indicators screen space canvas fix, enimies (red)
- Positions of interest are on your targeter and put an reference frame indicator on you screen + looks like plus sign.
- HudManager gets weapons and make a indicator target for linear guns
---
- Thruster allocation returns throttles and applies it to thruster effects
- AI move to position(relitive, long distances, hovering) decided by mission and dialouge controllers, Engage is intercept but with an offset on the target position behind or infront of target, evade is just turning and burning away from target or 'random' burn directions.
---
- Dialouge shows up above ships so you have to be close to them if you want to talk, meaning talking happens before or after combat, and the enime will try to show you messages by leaving messages.
- Dialouge noise 'static talking effect'
- Mission zones spawn ships
---
- Volumetric atmosphere with noisy look
- Generate scaled mesh, for planets and vessels, realtime on mesh change scaled thrusters
---
**Priority**
- Make railgun feel like mac cannons instakill terrible accuracy
- Shrapnel, and explosion
- Scaled space uses render textures of celestials(clouds things on surface) and renders through a shader and transforms data to local space, projector for objects in scaled space that dont need a celestial shadow cast, large vessels, stations, and debris, and anytime a local object needs a shadow on a scaled object
---
- Scatter a ton of missions around the solar system
- Show orbital predictions always cause so important to decisions?
- Make my own lighting system for up local space, use camera to make 4 depth cascades and then 4k or 8k and kawase blur / sofening and antialicing with upscale need 30% increase in resolution
- GT7 tonemapping for better coloring
- Shadow Penumbra with a blur

# Maybe
- IsEclipsed ray cast check on exposer manager
- Place texture quad with shrapnel effect on bullet hit
- Clouds use billboards (multiable angles, billboard always faces render direction, interpelate between textures, noisy) and have an extra quad that you can use to create god rays

# Story
Pollution: high biological contamination

Searching for solutions...

Exterminate biologicals

Pilot Persona System

Select a suitable pilot...

(Enter Name)

(Names list out)

Pilot Persona Found: Name

Starting Pilot Persona Simulation

---

FOR THE WEAK MASTERS

I'LL STEAL MY ENIMIES SKY

THEY BUILD MACHINES OF WAR TO STOP ME

THEY POLUTED THEIR WORLD FOR NOTHING
NOW...
THEY MUST LEAVE

Ahh, It seems my enmey has a low tech levels, slower ships weaker bombs, interesting only short distance communications, 
with how high there space presence is its astounding they even comunicate at all, Lets see how they react to my presense, 
lets find a ship and if they signal back we can attempt to comunicate and gather information.

...

What are the controls for this thing?

AI: WASDRFQE,SPACE,LEFTCLICK,RIGHTCLICK,SHIFT,ALT,ALT+SCROLL,SCROLL

Ow so you can turn and click to turn the vehicle!