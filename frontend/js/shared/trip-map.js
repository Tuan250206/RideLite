async function renderTripMap(containerId, trip) {
  const container = document.getElementById(containerId);
  if (!container) throw new Error(`Không tìm thấy vùng bản đồ "${containerId}".`);

  const hasPickup = trip.pickupLat != null && trip.pickupLng != null;
  const hasDropoff = trip.dropoffLat != null && trip.dropoffLng != null;
  const pickup = hasPickup
    ? { lat: Number(trip.pickupLat), lng: Number(trip.pickupLng) }
    : null;
  const dropoff = hasDropoff
    ? { lat: Number(trip.dropoffLat), lng: Number(trip.dropoffLng) }
    : null;

  const isValidCoordinate = ({ lat, lng }) =>
    Number.isFinite(lat) &&
    Number.isFinite(lng) &&
    lat >= -90 &&
    lat <= 90 &&
    lng >= -180 &&
    lng <= 180;

  if ((pickup && !isValidCoordinate(pickup)) ||
      (dropoff && !isValidCoordinate(dropoff))) {
    throw new Error("Chuyến đi chưa có tọa độ điểm đón hoặc điểm trả hợp lệ.");
  }

  if (container.tripMap) container.tripMap.remove();

  const mapCenter = pickup || dropoff || { lat: 10.7769, lng: 106.7009 };
  const map = L.map(container).setView(
    [mapCenter.lat, mapCenter.lng],
    pickup && dropoff ? 13 : 12
  );
  container.tripMap = map;

  const tileProviders = [
    {
      url: "https://server.arcgisonline.com/ArcGIS/rest/services/World_Street_Map/MapServer/tile/{z}/{y}/{x}",
      options: {
        maxZoom: 19,
        attribution:
          "Tiles &copy; Esri, HERE, Garmin, &copy; OpenStreetMap contributors, and the GIS User Community"
      }
    },
    {
      url: "https://{s}.tile.openstreetmap.de/{z}/{x}/{y}.png",
      options: {
        maxZoom: 19,
        attribution: "&copy; OpenStreetMap contributors"
      }
    }
  ];
  let activeTileLayer;
  let fallbackNotice;

  const showFallbackNotice = () => {
    if (fallbackNotice) return;

    fallbackNotice = L.control({ position: "topright" });
    fallbackNotice.onAdd = () => {
      const notice = L.DomUtil.create("div", "leaflet-control");
      notice.textContent =
        "Không tải được nền bản đồ; vẫn hiển thị điểm đón, điểm trả và tuyến.";
      notice.style.cssText =
        "max-width:220px;padding:8px 10px;background:#fff;border-radius:4px;box-shadow:0 1px 5px #0005;font-size:12px";
      return notice;
    };
    fallbackNotice.addTo(map);
  };

  const activateTileProvider = (providerIndex) => {
    if (providerIndex >= tileProviders.length) {
      showFallbackNotice();
      return;
    }

    const provider = tileProviders[providerIndex];
    const layer = L.tileLayer(provider.url, provider.options);
    layer.once("tileerror", () => {
      if (layer !== activeTileLayer) return;
      map.removeLayer(layer);
      activeTileLayer = null;
      activateTileProvider(providerIndex + 1);
    });
    activeTileLayer = layer;
    layer.addTo(map);
  };

  activateTileProvider(0);

  const createPopup = (title, address) => {
    const content = document.createElement("div");
    const heading = document.createElement("strong");
    const detail = document.createElement("div");
    heading.textContent = title;
    detail.textContent = address || "Chưa có địa chỉ";
    content.append(heading, detail);
    return content;
  };

  if (pickup) {
    L.marker([pickup.lat, pickup.lng])
      .addTo(map)
      .bindPopup(createPopup("Điểm đón", trip.pickupAddress));
  }
  if (dropoff) {
    L.marker([dropoff.lat, dropoff.lng])
      .addTo(map)
      .bindPopup(createPopup("Điểm trả", trip.dropoffAddress));
  }

  if (pickup && dropoff) {
    const bounds = L.latLngBounds([
      [pickup.lat, pickup.lng],
      [dropoff.lat, dropoff.lng]
    ]);
    map.fitBounds(bounds, { padding: [40, 40] });

    let routeLayer = L.polyline(
      [
        [pickup.lat, pickup.lng],
        [dropoff.lat, dropoff.lng]
      ],
      {
        color: "#3498db",
        weight: 5,
        opacity: 0.65,
        dashArray: "8 8"
      }
    ).addTo(map);

    try {
      const routeUrl =
        `https://router.project-osrm.org/route/v1/driving/` +
        `${pickup.lng},${pickup.lat};${dropoff.lng},${dropoff.lat}` +
        "?overview=full&geometries=geojson";
      const response = await fetch(routeUrl);
      if (!response.ok) {
        throw new Error(`Dịch vụ chỉ đường trả về HTTP ${response.status}.`);
      }
      if (container.tripMap !== map) return map;

      const routeData = await response.json();
      if (container.tripMap !== map) return map;
      const route = routeData.routes?.[0];
      if (route?.geometry?.coordinates?.length) {
        const points = route.geometry.coordinates.map(([lng, lat]) => [lat, lng]);
        routeLayer.remove();
        routeLayer = L.polyline(points, {
          color: "#3498db",
          weight: 6,
          opacity: 0.8
        }).addTo(map);
        map.fitBounds(routeLayer.getBounds(), { padding: [40, 40] });
      } else {
        console.warn("Không tìm thấy tuyến đường phù hợp trên bản đồ.");
      }
    } catch (error) {
      console.warn("Không tải được tuyến đường; vẫn hiển thị hai điểm đã chọn.", error);
    }
  }

  L.control.scale({ imperial: false }).addTo(map);
  setTimeout(() => {
    if (container.tripMap === map) map.invalidateSize();
  }, 0);
  return map;
}
