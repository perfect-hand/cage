import { ChangeDetectionStrategy, Component, EventEmitter, Input, Output } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { ExpressionEditor } from './expression-editor';
import { ExpressionDto, MutationDto, newMutation } from './trigger-model';

type Field = { key: string; label: string; kind: 'text' | 'expression' };
const mutationFields: Record<MutationDto['$type'], Field[]> = {
  CompositeMutation: [],
  ForEachEntityMutation: [{ key: 'loopVariable', label: 'Loop variable', kind: 'text' }, { key: 'list', label: 'Entity list', kind: 'expression' }],
  RepeatMutation: [{ key: 'times', label: 'Times', kind: 'expression' }],
  MoveEntityMutation: [
    { key: 'entityToMove', label: 'Entity to move', kind: 'expression' },
    { key: 'sourceEntity', label: 'Source entity', kind: 'expression' },
    { key: 'sourceAttribute', label: 'Source attribute', kind: 'text' },
    { key: 'targetEntity', label: 'Target entity', kind: 'expression' },
    { key: 'targetAttribute', label: 'Target attribute', kind: 'text' },
  ],
  SetIntegerAttributeMutation: [{ key: 'entity', label: 'Entity', kind: 'expression' }, { key: 'attribute', label: 'Attribute', kind: 'text' }, { key: 'newValue', label: 'New value', kind: 'expression' }],
  ShuffleEntityListMutation: [{ key: 'entity', label: 'Entity', kind: 'expression' }, { key: 'attribute', label: 'Attribute', kind: 'text' }],
};

@Component({
  selector: 'mutation-editor',
  imports: [ExpressionEditor, MatButtonModule],
  templateUrl: './mutation-editor.html',
  styleUrl: './trigger-editor.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MutationEditor {
  @Input({ required: true }) mutation!: MutationDto;
  @Input() availableVariables: string[] = [];
  @Input() readOnly = false;
  @Output() readonly mutationChange = new EventEmitter<MutationDto>();
  readonly types = Object.keys(mutationFields) as MutationDto['$type'][];
  newAction(): MutationDto { return newMutation('SetIntegerAttributeMutation'); }

  fields(): Field[] { return mutationFields[this.mutation.$type]; }
  childVariables(): string[] {
    if (this.mutation.$type !== 'ForEachEntityMutation' || !this.mutation.loopVariable.trim()) {
      return this.availableVariables;
    }
    return [...this.availableVariables, this.mutation.loopVariable];
  }
  text(key: string): string { return (this.mutation as unknown as Record<string, string>)[key]; }
  expression(key: string): ExpressionDto { return (this.mutation as unknown as Record<string, ExpressionDto>)[key]; }
  setType(type: string): void {
    if (this.types.includes(type as MutationDto['$type'])) this.emit(newMutation(type as MutationDto['$type']));
  }
  setField(key: string, value: string | ExpressionDto): void {
    this.emit({ ...this.mutation, [key]: value });
  }
  setMutations(mutations: MutationDto[]): void {
    if ('mutations' in this.mutation) this.emit({ ...this.mutation, mutations });
  }
  replace(mutations: MutationDto[], index: number, value: MutationDto): void {
    this.setMutations(mutations.map((item, i) => i === index ? value : item));
  }
  remove(mutations: MutationDto[], index: number): void {
    this.setMutations(mutations.filter((_, i) => i !== index));
  }
  move(mutations: MutationDto[], index: number, offset: number): void {
    const target = index + offset;
    if (target < 0 || target >= mutations.length) return;
    const result = [...mutations];
    [result[index], result[target]] = [result[target], result[index]];
    this.setMutations(result);
  }
  emit(mutation: MutationDto): void { if (!this.readOnly) this.mutationChange.emit(mutation); }
}
