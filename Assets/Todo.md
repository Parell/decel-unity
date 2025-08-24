**Test**
- Play dialouge at diffrent health levels.
- Spawn and destroy enemies spawned from a mission zone.
- Vessel combat AI tested near and far from planets.
- Test transfers, hovering / relitive flight.
- Test performance with diagetic health system, Shrapnel, fracture, deformation, smoke, leaking.

**Tomorrow**
- Test reworked Thruster and Thruster Allocator
- Test Terrain seaming idea based on LEB
- Indicator Icon, diffrent Image types, Dot, Enemy, Station, Home, Unknown, Location, Future-Location, fade out, Colapsable

**Lighting & Graphics**
- ~~Local space uses 10km of real time lighting and no lighting on celestials.~~
- Scaled space uses render textures of celestials(clouds things on surface) and renders through a shader and transforms data to local space, projector for objects in scaled space that dont need a celestial shadow cast, large vessels, stations, and debris, and anytime a local object needs a shadow on a scaled object.

- Exposure manager need to also check for eclipses and dim light.
- Attenuate light of star based on distance. Intensity / 4(pi)d^2

- Scattering model https://inria.hal.science/inria-00288758v1/file/article.pdf and new https://ebruneton.github.io/precomputed_atmospheric_scattering/
- Clouds use billboards and have an extra quad that you can use to create god rays or maybe the inverse with Crepuscular rays, https://github.com/rbray89/EnvironmentalVisualEnhancements.
