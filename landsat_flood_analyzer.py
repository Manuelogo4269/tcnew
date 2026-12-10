#!/usr/bin/env python3
"""
RutaVIVA — Módulo Satelital Landsat 8/9
Detección de Inundaciones e Inferencia del Índice NDWI para Alertas Tempranas

Este script consulta directamente la API abierta STAC (SpatioTemporal Asset Catalog)
de Microsoft Planetary Computer / USGS sin requerir claves de pago ($0 USD).
"""

import json
import requests
import sys

# Asegurar compatibilidad de consola en Windows con caracteres UTF-8
if sys.platform == "win32":
    sys.stdout.reconfigure(encoding='utf-8', errors='replace')

def buscar_escena_landsat(bbox, fecha_inicio="2026-06-01", fecha_fin="2026-10-23", max_nubes=20):
    """
    Busca escenas de Landsat 8 y Landsat 9 (Collection 2 Level-2)
    sobre un bounding box geográfico determinado.
    """
    stac_url = "https://planetarycomputer.microsoft.com/api/stac/v1/search"
    payload = {
        "collections": ["landsat-c2-l2"],
        "bbox": bbox,
        "datetime": f"{fecha_inicio}T00:00:00Z/{fecha_fin}T23:59:59Z",
        "limit": 5,
        "query": {
            "eo:cloud_cover": {"lt": max_nubes}
        },
        "sortby": [
            {"field": "properties.datetime", "direction": "desc"}
        ]
    }
    
    print(f"🛰️ Buscando escenas Landsat 8/9 para BBOX: {bbox}...")
    resp = requests.post(stac_url, json=payload, timeout=15)
    
    if resp.status_code != 200:
        print(f"❌ Error al consultar STAC API: {resp.status_code}")
        return None
        
    data = resp.json()
    features = data.get("features", [])
    print(f"✅ Se encontraron {len(features)} escenas disponibles con menos de {max_nubes}% de nubes.\n")
    return features

def procesar_escena(feature):
    """
    Extrae los metadatos y las URLs de las bandas espectrales necesarias
    para el cálculo del índice de agua NDWI (Normalized Difference Water Index).
    
    Fórmula de McFeeters (1996):
        NDWI = (Green - NIR) / (Green + NIR)
        Landsat 8/9: Banda 3 (Verde) y Banda 5 (NIR)
    """
    scene_id = feature["id"]
    props = feature["properties"]
    assets = feature["assets"]
    
    fecha = props.get("datetime")
    nubes = props.get("eo:cloud_cover")
    plataforma = props.get("platform", "Landsat")
    
    print("=" * 60)
    print(f"📡 ID de Escena:     {scene_id}")
    print(f"🚀 Plataforma:       {plataforma.upper()}")
    print(f"📅 Fecha de Captura: {fecha}")
    print(f"☁️ Cobertura Nubosa: {nubes:.2f}%")
    print("=" * 60)
    
    banda_verde = assets.get("green", {}).get("href")
    banda_nir = assets.get("nir08", {}).get("href")
    banda_roja = assets.get("red", {}).get("href")
    banda_swir1 = assets.get("swir16", {}).get("href")
    
    print("\n📦 Activos y Bandas Espectrales para RutaVIVA:")
    print(f"  • Banda 3 (Verde - Reflectancia Pluvial):  {banda_verde[:80]}...")
    print(f"  • Banda 5 (NIR - Absorción en Agua):       {banda_nir[:80]}...")
    print(f"  • Banda 4 (Rojo - Trama Urbana):           {banda_roja[:80]}...")
    print(f"  • Banda 6 (SWIR1 - MNDWI / Humedad Suelo): {banda_swir1[:80]}...")
    
    # URL de mosaico XYZ listo para Leaflet / Flutter / MapLibre
    tile_url = (
        "https://planetarycomputer.microsoft.com/api/data/v1/item/tiles/WebMercatorQuad/{z}/{x}/{y}@1x?"
        f"collection=landsat-c2-l2&item={scene_id}"
        "&expression=(green-nir08)/(green%2Bnir08)&colormap_name=blues&rescale=-0.2,0.4"
    )
    print("\n🗺️ Capa Tile WMS/XYZ calculada en la nube (NDWI en vivo):")
    print(f"  {tile_url}\n")
    
    return {
        "id": scene_id,
        "date": fecha,
        "cloud_cover": nubes,
        "tile_xyz": tile_url
    }

def generar_geojson_evacuacion_ejemplo():
    """
    Crea un archivo GeoJSON de ejemplo simulando las calles bloqueadas
    y la zona segura calculada a partir de los datos Landsat.
    """
    geojson = {
        "type": "FeatureCollection",
        "metadata": {
            "source": "Landsat 9 + RutaVIVA Risk Engine",
            "city": "Zacatecas, Zac., México",
            "algorithm": "NDWI > 0.12 Thresholding"
        },
        "features": [
            {
                "type": "Feature",
                "properties": {
                    "tipo": "zona_inundada",
                    "peligro": "ALTO",
                    "calle": "Arroyo de la Plata / Blvd. Adolfo López Mateos",
                    "calado_m": 0.95
                },
                "geometry": {
                    "type": "Polygon",
                    "coordinates": [[
                        [-102.5765, 22.7750],
                        [-102.5720, 22.7735],
                        [-102.5680, 22.7690],
                        [-102.5650, 22.7640],
                        [-102.5675, 22.7635],
                        [-102.5710, 22.7675],
                        [-102.5745, 22.7720],
                        [-102.5765, 22.7750]
                    ]]
                }
            },
            {
                "type": "Feature",
                "properties": {
                    "tipo": "refugio_seguro",
                    "nombre": "Centro Comunitario Zacatecas",
                    "capacidad_personas": 250,
                    "estado": "ACTIVO"
                },
                "geometry": {
                    "type": "Point",
                    "coordinates": [-102.5590, 22.7630]
                }
            }
        ]
    }
    
    salida = "rutas_inundacion_landsat_zacatecas.geojson"
    with open(salida, "w", encoding="utf-8") as f:
        json.dump(geojson, f, indent=2, ensure_ascii=False)
    print(f"💾 Archivo de alerta guardado con éxito: {salida}")

if __name__ == "__main__":
    # Bounding box del área metropolitana de Zacatecas - Guadalupe
    # [min_lon, min_lat, max_lon, max_lat]
    bbox_zacatecas = [-102.65, 22.70, -102.50, 22.85]
    
    print("==================================================")
    print("    RutaVIVA — Pipeline Satelital Landsat 8/9     ")
    print("==================================================")
    
    escenas = buscar_escena_landsat(bbox_zacatecas)
    if escenas:
        mas_reciente = escenas[0]
        datos = procesar_escena(mas_reciente)
        generar_geojson_evacuacion_ejemplo()
        print("\n✨ Proceso completado exitosamente.")
        print("💡 Puedes abrir 'prototipo_landsat_rutaviva.html' para visualizar la interfaz gráfica.")
    else:
        print("No se encontraron escenas recientes con esos filtros.")
