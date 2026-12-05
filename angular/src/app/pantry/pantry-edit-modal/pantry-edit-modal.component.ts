import { LocalizationPipe } from '@abp/ng.core';
import { ModalComponent } from '@abp/ng.theme.shared';
import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, OnInit, inject, input, output, signal } from '@angular/core';
import { AbstractControl, FormBuilder, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { finalize } from 'rxjs';
import { PantryItemDto, PantryService, UpdatePantryItemDto } from '@proxy/pantry';

// El límite de la interfaz evita perder precisión al serializar números de JavaScript.
export const UNIT_MAX_LENGTH = 50;
export const QUANTITY_MAX = 999999999999.99;
export const PRIVATE_NOTE_MAX_LENGTH = 500;

export function validDate(control: AbstractControl): ValidationErrors | null {
  const value = control.value as string | null;
  if (!value) return null;
  const parts = /^(\d{4})-(\d{2})-(\d{2})$/.exec(value);
  if (!parts) return { invalidDate: true };
  const [, yearText, monthText, dayText] = parts;
  const year = Number(yearText), month = Number(monthText), day = Number(dayText);
  const date = new Date(0);
  date.setUTCFullYear(year, month - 1, day);
  return year > 0 && date.getUTCFullYear() === year && date.getUTCMonth() === month - 1 && date.getUTCDate() === day
    ? null : { invalidDate: true };
}

export function maxTwoDecimals(control: AbstractControl): ValidationErrors | null {
  const value = control.value as number | null;
  if (value === null || value === undefined) return null;
  const [mantissa, exponentText = '0'] = value.toString().toLowerCase().split('e');
  const decimalPlaces = (mantissa.split('.')[1]?.length ?? 0) - Number(exponentText);
  return decimalPlaces <= 2 ? null : { decimals: true };
}

@Component({
  selector: 'app-pantry-edit-modal',
  imports: [ReactiveFormsModule, LocalizationPipe, ModalComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <abp-modal [visible]="true" (visibleChange)="onVisibleChange($event)" [busy]="saving()">
      <ng-template #abpHeader>
        <h3>{{ '::Pantry:EditTitle' | abpLocalization }}</h3>
      </ng-template>

      <ng-template #abpBody>
        <p class="fw-bold">{{ item().productName || ('::Pantry:Unavailable' | abpLocalization) }}</p>

        @if (serverError()) {
          <div class="alert alert-danger" role="alert">{{ serverError()! | abpLocalization }}</div>
        }

        <form [formGroup]="form" (ngSubmit)="save()" novalidate>
          <div class="mb-3">
            <label class="form-label" for="quantity">{{ '::Pantry:Quantity' | abpLocalization }}</label>
            <input id="quantity" type="number" step="any" min="0" class="form-control" formControlName="quantity"
              [attr.aria-describedby]="keepsStoredQuantity() ? 'storedQuantity' : null" />
            @if (keepsStoredQuantity()) {
              <div id="storedQuantity" class="form-text">
                {{ '::Pantry:StoredQuantity' | abpLocalization: (item().quantityText ?? item().quantity?.toString() ?? '') }}
              </div>
            }
            @if (form.controls.quantity.touched) {
              @if (form.controls.quantity.hasError('min')) {
                <div class="text-danger small">{{ '::Pantry:QuantityInvalid' | abpLocalization }}</div>
              }
              @if (form.controls.quantity.hasError('max')) {
                <div class="text-danger small">{{ '::Pantry:QuantityTooLarge' | abpLocalization }}</div>
              }
              @if (form.controls.quantity.hasError('decimals')) {
                <div class="text-danger small">{{ '::Pantry:QuantityDecimals' | abpLocalization }}</div>
              }
            }
          </div>

          <div class="mb-3">
            <label class="form-label" for="unit">{{ '::Pantry:Unit' | abpLocalization }}</label>
            <input id="unit" type="text" class="form-control" formControlName="unit" />
            @if (form.controls.unit.touched && form.controls.unit.errors) {
              <div class="text-danger small">{{ '::Pantry:UnitTooLong' | abpLocalization }}</div>
            }
          </div>

          <div class="mb-3">
            <label class="form-label" for="expirationDate">{{ '::Pantry:ExpirationDate' | abpLocalization }}</label>
            <input id="expirationDate" type="date" class="form-control" formControlName="expirationDate" />
            @if (form.controls.expirationDate.touched && form.controls.expirationDate.errors) {
              <div class="text-danger small">{{ '::Pantry:DateInvalid' | abpLocalization }}</div>
            }
          </div>
          <div class="mb-3">
            <label class="form-label" for="privateNote">{{ '::Pantry:PrivateNote' | abpLocalization }}</label>
            <textarea id="privateNote" class="form-control" rows="3" formControlName="privateNote"
              [attr.aria-invalid]="form.controls.privateNote.touched && form.controls.privateNote.invalid"
              aria-describedby="privateNoteLength"></textarea>
            <div id="privateNoteLength"
              [class.text-danger]="form.controls.privateNote.touched && form.controls.privateNote.invalid"
              class="form-text">
              {{ '::Pantry:PrivateNoteMaxLength' | abpLocalization: privateNoteMaxLength }}
            </div>
          </div>
        </form>
      </ng-template>

      <ng-template #abpFooter>
        <button type="button" class="btn btn-secondary" [disabled]="saving()" (click)="closed.emit()">
          {{ '::Pantry:Cancel' | abpLocalization }}
        </button>
        <button type="button" class="btn btn-primary" [disabled]="saving()" (click)="save()">
          {{ '::Pantry:Save' | abpLocalization }}
        </button>
      </ng-template>
    </abp-modal>
  `,
})
export class PantryEditModalComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly pantry = inject(PantryService);
  private readonly quantityMaximum = Validators.max(QUANTITY_MAX);

  readonly item = input.required<PantryItemDto>();
  readonly saved = output<void>();
  readonly closed = output<void>();

  readonly saving = signal(false);
  readonly serverError = signal<string | null>(null);
  readonly privateNoteMaxLength = String(PRIVATE_NOTE_MAX_LENGTH);

  readonly form = this.fb.group({
    quantity: this.fb.control<number | null>(null, [
      Validators.min(0),
      control => this.keepsStoredQuantity(control.value)
        ? null
        : this.quantityMaximum(control) ?? maxTwoDecimals(control),
    ]),
    unit: this.fb.control<string | null>(null, [Validators.maxLength(UNIT_MAX_LENGTH)]),
    expirationDate: this.fb.control<string | null>(null, [validDate]),
    privateNote: this.fb.nonNullable.control('', [Validators.maxLength(PRIVATE_NOTE_MAX_LENGTH)]),
  });

  ngOnInit(): void {
    const item = this.item();
    this.form.patchValue({
      quantity: item.quantity ?? null,
      unit: item.unit ?? null,
      expirationDate: item.expirationDate ?? null,
      privateNote: item.privateNote ?? '',
    });
  }

  onVisibleChange(visible: boolean): void {
    if (!visible) this.closed.emit();
  }

  keepsStoredQuantity(value: number | null = this.form.controls.quantity.value): boolean {
    return value !== null && value > QUANTITY_MAX && value === this.item().quantity;
  }

  save(): void {
    if (this.saving()) return;
    if (this.form.invalid) {
      this.form.markAllAsTouched(); // no se invoca al servidor
      return;
    }

    const value = this.form.getRawValue();
    const body: UpdatePantryItemDto = {
      unit: value.unit?.trim() || null,
      expirationDate: value.expirationDate || null,
    };
    if (this.keepsStoredQuantity(value.quantity)) {
      body.preserveQuantity = true;
    } else {
      body.quantity = value.quantity;
    }
    if (value.privateNote !== (this.item().privateNote ?? '')) {
      body.privateNote = value.privateNote === '' ? null : value.privateNote;
    }

    this.saving.set(true);
    this.serverError.set(null);

    // skipHandleError: el error se muestra dentro del modal para no perder lo ingresado.
    this.pantry
      .update(this.item().id!, body, { skipHandleError: true })
      .pipe(finalize(() => this.saving.set(false)))
      .subscribe({
        next: () => this.saved.emit(),
        error: (err: HttpErrorResponse) =>
          this.serverError.set(err.status === 400 ? '::Pantry:ServerValidationError' : '::Pantry:SaveError'),
      });
  }
}
