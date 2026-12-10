import requests
import json

# Test routing in Zacatecas from Av. Universidad
# Start point on Av Universidad (near UAZ): lat=22.7664, lon=-102.5601
# Waypoint 1 on Calzada Solidaridad: lat=22.7702, lon=-102.5391
# Destination: Centro Comunitario / Refugio seguro: lat=22.7565, lon=-102.5220

start = (-102.5601, 22.7664)
mid = (-102.5391, 22.7702)
end = (-102.5260, 22.7580)

# 1. Safe Route (via Av. Universidad -> Calzada Solidaridad -> Refugio)
coords_str = f"{start[0]},{start[1]};{mid[0]},{mid[1]};{end[0]},{end[1]}"
url = f"https://router.project-osrm.org/route/v1/driving/{coords_str}?overview=full&geometries=geojson&steps=true"

r = requests.get(url, headers={"User-Agent": "RutaVIVA-Prototype/1.0"})
data = r.json()
print("OSRM Code:", data.get("code"))

if data.get("code") == "Ok":
    route = data["routes"][0]
    print("Distance:", round(route["distance"]/1000, 2), "km")
    print("Duration:", round(route["duration"]/60, 1), "min")
    coords = route["geometry"]["coordinates"]
    print("Total coordinate points:", len(coords))
    
    # Let's see instructions
    for leg in route["legs"]:
        for step in leg["steps"]:
            m = step.get("maneuver", {})
            print(f"Step: {m.get('type')} {m.get('modifier')} on '{step.get('name')}' ({round(step.get('distance'))}m)")
    
    with open("osrm_safe_route.json", "w") as f:
        json.dump(route, f, indent=2)
