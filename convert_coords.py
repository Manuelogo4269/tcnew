import json

with open("exact_safe_route.json") as f:
    coords = json.load(f)

# Convert [lon, lat] to [lat, lon]
latlngs = [[round(pt[1], 5), round(pt[0], 5)] for pt in coords]

print(f"Total points: {len(latlngs)}")
print("First point:", latlngs[0])
print("Middle point:", latlngs[len(latlngs)//2])
print("Last point:", latlngs[-1])

with open("exact_blocked_route.json") as f:
    b_coords = json.load(f)
b_latlngs = [[round(pt[1], 5), round(pt[0], 5)] for pt in b_coords]

# Save as compact JS snippets
with open("route_data_js.json", "w") as f:
    json.dump({
        "safe_route": latlngs,
        "blocked_route": b_latlngs,
        "start": latlngs[0],
        "end": latlngs[-1],
        "blocked_point": b_latlngs[-1]
    }, f)

print("Saved route_data_js.json successfully")
