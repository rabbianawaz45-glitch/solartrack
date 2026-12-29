import { AfterViewInit, Component, ElementRef, OnDestroy, output, viewChild } from '@angular/core';
import SignaturePad from 'signature_pad';

@Component({
  selector: 'app-signature-box',
  template: `
    <p>Customer signature</p>
    <canvas #canvas aria-label="Sign here"></canvas>
    <button type="button" (click)="clear()">Clear signature</button>`,
  styles: `
    canvas { display: block; width: 100%; height: 180px; border: 2px dashed #777; border-radius: 8px;
      background: #fff; touch-action: none; }
    p, button { font-size: 16px; }
    button { min-height: 48px; padding: 0 16px; margin-top: 8px; }`
})
export class SignatureBox implements AfterViewInit, OnDestroy {
  /** PNG of the signature, or null when the box is empty. */
  readonly signatureChange = output<Blob | null>();
  private readonly canvas = viewChild.required<ElementRef<HTMLCanvasElement>>('canvas');
  private pad?: SignaturePad;

  ngAfterViewInit(): void {
    const canvas = this.canvas().nativeElement;
    const ratio = Math.max(window.devicePixelRatio || 1, 1);
    canvas.width = canvas.offsetWidth * ratio;
    canvas.height = canvas.offsetHeight * ratio;
    canvas.getContext('2d')?.scale(ratio, ratio);
    this.pad = new SignaturePad(canvas, { backgroundColor: '#ffffff' });
    this.pad.clear();
    this.pad.addEventListener('endStroke', () => this.save());
  }

  save(): void {
    this.canvas().nativeElement.toBlob((blob) => this.signatureChange.emit(blob), 'image/png');
  }

  clear(): void {
    this.pad?.clear();
    this.signatureChange.emit(null);
  }

  ngOnDestroy(): void {
    this.pad?.off();
  }
}
