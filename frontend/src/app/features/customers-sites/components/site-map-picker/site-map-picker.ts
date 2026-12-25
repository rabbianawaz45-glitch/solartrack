import { AfterViewInit, Component, ElementRef, EventEmitter, Input, OnDestroy, Output, ViewChild } from '@angular/core';
import * as L from 'leaflet';

export interface Coordinates {
  latitude: number;
  longitude: number;
}

@Component({
  selector: 'app-site-map-picker',
  standalone: true,
  template: `
    <div class="picker-heading">
      <strong>Site coordinates</strong>
      <span>Click the map to place the site marker.</span>
    </div>
    <div #mapElement class="map" role="application" aria-label="Choose site coordinates on OpenStreetMap"></div>
  `,
  styleUrl: './site-map-picker.scss'
})
export class SiteMapPicker implements AfterViewInit, OnDestroy {
  @Input() latitude: number | null = null;
  @Input() longitude: number | null = null;
  @Output() readonly coordinatesSelected = new EventEmitter<Coordinates>();
  @ViewChild('mapElement', { static: true }) private mapElement!: ElementRef<HTMLDivElement>;

  private map?: L.Map;
  private marker?: L.CircleMarker;

  ngAfterViewInit(): void {
    const center: L.LatLngExpression =
      this.latitude !== null && this.longitude !== null
        ? [this.latitude, this.longitude]
        : [31.5204, 74.3587];

    this.map = L.map(this.mapElement.nativeElement).setView(center, 13);
    L.tileLayer('https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png', {
      maxZoom: 19,
      attribution: '&copy; OpenStreetMap contributors'
    }).addTo(this.map);

    this.map.on('click', (event: L.LeafletMouseEvent) => this.select(event.latlng));
    if (this.latitude !== null && this.longitude !== null) {
      this.setMarker(L.latLng(this.latitude, this.longitude));
    }

    setTimeout(() => this.map?.invalidateSize(), 0);
  }

  ngOnDestroy(): void {
    this.map?.remove();
  }

  private select(position: L.LatLng): void {
    this.setMarker(position);
    this.coordinatesSelected.emit({
      latitude: position.lat,
      longitude: position.lng
    });
  }

  private setMarker(position: L.LatLng): void {
    if (!this.map) return;
    if (this.marker) this.marker.setLatLng(position);
    else this.marker = L.circleMarker(position, { radius: 8, color: '#155eef', fillColor: '#155eef', fillOpacity: 0.9 }).addTo(this.map);
  }
}
