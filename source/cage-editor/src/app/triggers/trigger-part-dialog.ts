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
  templateUrl: './trigger-part-dialog.html',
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
