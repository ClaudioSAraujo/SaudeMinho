let map = null;
let layers = {};
let clusterGroups = {};
let dotNetRef = null;
let analysisLayer = null;
let _paragensHighlight = null;

const icons = {
    'hospital': L.icon({ iconUrl: '/icons/hospital.png', iconSize: [32, 32], iconAnchor: [16, 16] }),
    'urgencias': L.icon({ iconUrl: '/icons/urgencia.png', iconSize: [32, 32], iconAnchor: [16, 16] }),
    'centros_saude': L.icon({ iconUrl: '/icons/centro_saude.png', iconSize: [32, 32], iconAnchor: [16, 16] }),
    'farmacias': L.icon({ iconUrl: '/icons/farmacia.png', iconSize: [32, 32], iconAnchor: [16, 16] }),
    'paragens_autocarro': L.icon({ iconUrl: '/icons/paragem.png', iconSize: [28, 28], iconAnchor: [14, 14] }),
    'estacoes_comboio': L.icon({ iconUrl: '/icons/comboio.png', iconSize: [32, 32], iconAnchor: [16, 16] }),
};

window.initMap = (center, zoom, dotNetHelper) => {
    if (map) map.remove();
    dotNetRef = dotNetHelper;

    map = L.map('map', {
        center: center,
        zoom: zoom,
        tap: false,
        maxZoom: 20
    });

    // Panes com z-index correto
    map.createPane('buffers');
    map.getPane('buffers').style.zIndex = 300;
    map.getPane('buffers').style.pointerEvents = 'none';

    map.createPane('markers');
    map.getPane('markers').style.zIndex = 600;

    map.createPane('clusters');
    map.getPane('clusters').style.zIndex = 650;

    L.tileLayer('https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png', {
        attribution: '© OpenStreetMap contributors',
        maxZoom: 20,
        maxNativeZoom: 19
    }).addTo(map);

    map.on('click', async (e) => {
        const lat = e.latlng.lat;
        const lng = e.latlng.lng;
        await dotNetRef.invokeMethodAsync('OnMapClick', lat, lng);
    });
};

window.addWmsLayer = (url, layerName, visible) => {
    if (layers[layerName]) map.removeLayer(layers[layerName]);

    const wmsLayer = L.tileLayer.wms(url, {
        layers: layerName,
        format: 'image/png',
        transparent: true,
        version: '1.1.1'
    });

    if (visible) wmsLayer.addTo(map);
    layers[layerName] = wmsLayer;
};

window.addGeoJsonClustered = (layerName, geojsonData, visible) => {
    if (clusterGroups[layerName]) {
        map.removeLayer(clusterGroups[layerName]);
    }

    const icon = icons[layerName];

    const cluster = L.markerClusterGroup({
        showCoverageOnHover: false,
        maxClusterRadius: 40,
        disableClusteringAtZoom: 16,
        spiderfyOnMaxZoom: true,
        zoomToBoundsOnClick: true,
        clusterPane: 'clusters',
        iconCreateFunction: (c) => {
            const count = c.getChildCount();
            return L.divIcon({
                html: `<div class="cluster-icon"><span>${count}</span></div>`,
                className: 'marker-cluster-custom',
                iconSize: [36, 36]
            });
        }
    });

    const geojson = JSON.parse(geojsonData);
    L.geoJSON(geojson, {
        pointToLayer: (feature, latlng) => {
            return L.marker(latlng, {
                icon: icon,
                pane: 'markers'
            });
        },
        onEachFeature: (feature, layer) => {
            const props = feature.properties;
            let popup = `<div style="font-family:sans-serif;max-width:220px">`;
            if (props.name) popup += `<b>${props.name}</b><br/>`;
            if (props.amenity) popup += `Tipo: ${props.amenity}<br/>`;
            if (props.healthcare) popup += `Saúde: ${props.healthcare}<br/>`;
            if (props.operator) popup += `Operador: ${props.operator}<br/>`;
            if (props.phone) popup += `Tel: ${props.phone}<br/>`;
            if (props.website) popup += `<a href="${props.website}" target="_blank">Website</a><br/>`;
            popup += `</div>`;
            layer.bindPopup(popup);

            // Ao clicar num serviço de saúde, notifica o Blazor
            const healthLayers = ['hospital', 'urgencias', 'centros_saude', 'farmacias'];
            if (healthLayers.includes(layerName)) {
                layer.on('click', async (e) => {
                    const latlng = e.target.getLatLng();
                    if (dotNetRef) {
                        await dotNetRef.invokeMethodAsync('OnServicoSaudeClick', latlng.lat, latlng.lng, props.name || 'Sem nome');
                    }
                });
            }
        }
    }).addTo(cluster);

    if (visible) cluster.addTo(map);
    clusterGroups[layerName] = cluster;
};

window.toggleLayer = (layerName, visible) => {
    if (layers[layerName]) {
        if (visible) map.addLayer(layers[layerName]);
        else map.removeLayer(layers[layerName]);
    }
    if (clusterGroups[layerName]) {
        if (visible) map.addLayer(clusterGroups[layerName]);
        else map.removeLayer(clusterGroups[layerName]);
    }
};

window.showPopup = (lat, lng, content) => {
    L.popup()
        .setLatLng([lat, lng])
        .setContent(content)
        .openOn(map);
};

window.drawAnalysisBuffers = (results, raioMetros) => {
    if (analysisLayer) {
        map.removeLayer(analysisLayer);
    }
    analysisLayer = L.layerGroup().addTo(map);

    results.forEach(r => {
        const color = r.temTransporte ? '#27ae60' : '#e74c3c';
        const icon = r.temTransporte ? '✅' : '❌';

        const circle = L.circle([r.lat, r.lng], {
            radius: raioMetros,
            color: color,
            fillColor: color,
            fillOpacity: 0.15,
            weight: 2,
            dashArray: '6, 4',
            pane: 'buffers'
        });

        circle.bindPopup(`
            <div style="font-family:sans-serif;max-width:200px">
                <b>${r.name}</b><br/>
                ${icon} ${r.temTransporte
                ? `${r.numParagens} paragem(ns) a ${raioMetros}m`
                : 'Sem transporte próximo'}
            </div>
        `);

        analysisLayer.addLayer(circle);
    });
};

window.clearAnalysis = () => {
    if (analysisLayer) {
        map.removeLayer(analysisLayer);
        analysisLayer = null;
    }
};

window.clearBuffers = () => {
    if (analysisLayer) {
        map.removeLayer(analysisLayer);
        analysisLayer = null;
    }
};


window.highlightParagem = (lat, lng, nome) => {
    if (_paragensHighlight) map.removeLayer(_paragensHighlight);
    _paragensHighlight = L.circleMarker([lat, lng], {
        radius: 12,
        color: '#f39c12',
        fillColor: '#f1c40f',
        fillOpacity: 0.85,
        weight: 3,
        pane: 'markers'
    }).addTo(map);
    _paragensHighlight.bindPopup(`🚌 <b>${nome || 'Paragem'}</b>`).openPopup();
    map.panTo([lat, lng]);
};

window.zoomToBounds = (minLng, minLat, maxLng, maxLat) => {
    const bounds = L.latLngBounds([minLat, minLng], [maxLat, maxLng]);
    map.fitBounds(bounds, { padding: [40, 40], maxZoom: 14 });
};