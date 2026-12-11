import { ChangeDetectionStrategy, Component, EventEmitter, Input, Output } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatTooltipModule } from '@angular/material/tooltip';
import { ExpressionEditor } from './expression-editor';
import { ExpressionDto } from './expression-model';
import { MutationDto, mutationDefinitions, mutationOptions, newDefaultMutation, newMutation } from './mutations-model';

@Component({
  selector: 'mutation-editor',
  imports: [ExpressionEditor, MatButtonModule, MatIconModule, MatTooltipModule],
  templateUrl: './mutation-editor.html',
  styleUrl: './trigger-editor.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MutationEditor {
  @Input({ required: true }) mutation!: MutationDto;
  @Input() availableVariables: string[] = [];
  @Input() readOnly = false;
  @Output() readonly mutationChange = new EventEmitter<MutationDto>();
  readonly mutationOptions = mutationOptions;
  newAction(): MutationDto { return newDefaultMutation(); }

  fields() { return mutationDefinitions[this.mutation.$type].fields; }
  childVariables(): string[] {
    if (this.mutation.$type !== 'ForEachEntityMutation' || !this.mutation.loopVariable.trim()) {
      return this.availableVariables;
    }
    return [...this.availableVariables, this.mutation.loopVariable];
  }
  text(key: string): string { return (this.mutation as unknown as Record<string, string>)[key]; }
  expression(key: string): ExpressionDto { return (this.mutation as unknown as Record<string, ExpressionDto>)[key]; }
  setType(type: string): void {
    if (Object.hasOwn(mutationDefinitions, type)) this.emit(newMutation(type as MutationDto['$type']));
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
