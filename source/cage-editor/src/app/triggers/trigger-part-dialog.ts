import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { comparisonOperatorOptions } from './comparison-operator-model';
import { ExpressionEditor } from './expression-editor';
import { ExpressionDto } from './expression-model';
import { MutationEditor } from './mutation-editor';
import { MutationDto, mutationOptions } from './mutations-model';

export interface TriggerPartDialogData {
  title: string;
  kind: 'expression' | 'operator' | 'text' | 'actionType' | 'nestedActions';
  value: ExpressionDto | MutationDto | string;
  availableVariables: string[];
}

@Component({
  selector: 'trigger-part-dialog',
  imports: [MatButtonModule, MatDialogModule, ExpressionEditor, MutationEditor],
  template: `
    <h2 mat-dialog-title>{{ data.title }}</h2>
    <mat-dialog-content>
      @switch (data.kind) {
        @case ('expression') {
          <expression-editor [expression]="expression()" [availableVariables]="data.availableVariables"
            (expressionChange)="value = $event" />
        }
        @case ('nestedActions') {
          <mutation-editor [mutation]="mutation()" [availableVariables]="data.availableVariables"
            (mutationChange)="value = $event" />
        }
        @case ('text') {
          <label>{{ data.title }}
            <input class="text-input" [value]="value" (input)="value = $any($event.target).value">
          </label>
        }
        @default {
          <label>{{ data.title }}
            <select class="text-input" [value]="value" (change)="value = $any($event.target).value">
              @for (option of options(); track option.value) {
                <option [value]="option.value" [selected]="option.value === value">{{ option.label }}</option>
              }
            </select>
          </label>
        }
      }
    </mat-dialog-content>
    <mat-dialog-actions>
      <button mat-button type="button" (click)="cancel()">Cancel</button>
      <button mat-button type="button" (click)="apply()">Apply</button>
    </mat-dialog-actions>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TriggerPartDialog {
  readonly data = inject<TriggerPartDialogData>(MAT_DIALOG_DATA);
  private readonly dialogRef = inject(MatDialogRef<TriggerPartDialog>);
  value = this.data.value;

  expression(): ExpressionDto { return this.value as ExpressionDto; }
  mutation(): MutationDto { return this.value as MutationDto; }
  options() { return this.data.kind === 'operator' ? comparisonOperatorOptions : mutationOptions; }
  cancel(): void { this.dialogRef.close(); }
  apply(): void { this.dialogRef.close(this.value); }
}
