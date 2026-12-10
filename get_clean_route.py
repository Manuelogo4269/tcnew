import requests
import json

# Let's adjust points to get ~4.8 km and 12 min
p_start = (-102.5645, 22.7663) # Av. Universidad
p_end   = (-102.5360, 22.7565) # Near Parque / Centro Comunitario

url = f"https://router.project-osrm.org/route/v1/driving/{p_start[0]},{p_start[1]};{p_end[0]},{p_end[1]}?overview=full&geometries=geojson&steps=true"
r = requests.get(url, headers={"User-Agent": "RutaVIVA-Prototype/1.0"})
data = r.json()
if data.get("code") == "Ok":
    route = data["routes"][0]
    dist_km = round(route["distance"] / 1000, 2)
    dur_min = round(route["duration"] / 60, 1)
    print("Distance:", dist_km, "km, Duration:", dur_min, "min")
    print("Coordinates count:", len(route["geometry"]["coordinates"]))
    
    # Save the exact coordinates for Leaflet
    with open("exact_safe_route.json", "w") as f:
        json.dump(route["geometry"]["coordinates"], f)

    # Let's also get a blocked route that goes through the lower flooded Boulevard
    # Middle point in flooded zone: (-102.5520, 22.7620)
    p_flood = (-102.5520, 22.7620)
    url_block = f"https://router.project-osrm.org/route/v1/driving/{p_start[0]},{p_start[1]};{p_flood[0]},{p_flood[1]}?overview=full&geometries=geojson"
    r_block = requests.get(url_block, headers={"User-Agent": "RutaVIVA-Prototype/1.0"})
    if r_block.json().get("code") == "Ok":
        with open("exact_blocked_route.json", "w") as f:
            json.dump(r_block.json()["routes"][0]["geometry"]["coordinates"], f)
        print("Blocked route coordinates saved.")
