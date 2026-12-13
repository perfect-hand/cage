import { ChangeDetectionStrategy, Component, EventEmitter, inject, Input, OnChanges, Output } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatTooltipModule } from '@angular/material/tooltip';
import { ExpressionDto } from './expression-model';
import { ExpressionConditionDto, TriggerDto, newExpression } from './trigger-model';
import { ComparisonOperatorDto, comparisonOperatorOptions } from './comparison-operator-model';
import { eventVariables, gameEventOptions, newDefaultEventName } from './game-event-model';
import { MutationDto, mutationDefinitions, newDefaultMutation, newMutation } from './mutations-model';
import { TriggerPartDialog, TriggerPartDialogData } from './trigger-part-dialog';
import { conditionSummary, expressionSummary, mutationFieldSummary, mutationSummary, operatorSummary } from './trigger-summary';

/**
 * Controlled editor: the host owns persistence and feeds each emitted value back
 * through `triggers`. No input objects are mutated.
 */
@Component({
  selector: 'trigger-editor',
  imports: [MatButtonModule, MatIconModule, MatTooltipModule],
  templateUrl: './trigger-editor.html',
  styleUrl: './trigger-editor.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TriggerEditor implements OnChanges {
  private readonly dialog = inject(MatDialog);
  @Input() triggers: TriggerDto[] = [];
  @Input() readOnly = false;
  @Output() readonly triggersChange = new EventEmitter<TriggerDto[]>();
  @Output() readonly saveTrigger = new EventEmitter<number>();
  @Output() readonly deleteTrigger = new EventEmitter<number>();
  selectedTriggerIndex: number | null = null;
  selectedPart: { kind: 'condition' | 'action'; index: number } | null = null;
  searchTerm = '';
  readonly eventOptions = gameEventOptions;
  readonly conditionSummary = conditionSummary;
  readonly expressionSummary = expressionSummary;
  readonly mutationSummary = mutationSummary;
  readonly mutationFieldSummary = mutationFieldSummary;
  readonly operatorSummary = operatorSummary;
  readonly mutationDefinitions = mutationDefinitions;

  ngOnChanges(): void {
    if (this.selectedTriggerIndex === null && this.triggers.length) {
      this.selectedTriggerIndex = 0;
    } else if (this.selectedTriggerIndex !== null && this.selectedTriggerIndex >= this.triggers.length) {
      this.selectedTriggerIndex = this.triggers.length ? this.triggers.length - 1 : null;
      this.selectedPart = null;
    }
    const trigger = this.selectedTrigger();
    if (this.selectedPart && (!trigger || this.selectedPart.index >=
        (this.selectedPart.kind === 'condition' ? trigger.conditions.length : trigger.actions.length))) this.selectedPart = null;
  }

  addTrigger(): void {
    this.selectedTriggerIndex = this.triggers.length;
    this.selectedPart = null;
    this.emit([...this.triggers, { name: 'New trigger', eventName: newDefaultEventName(), conditions: [], actions: [] }]);
  }
  filteredTriggers(): { trigger: TriggerDto; index: number }[] {
    const searchTerm = this.searchTerm.trim().toLowerCase();
    return this.triggers.map((trigger, index) => ({ trigger, index }))
      .filter(({ trigger }) => trigger.name.toLowerCase().includes(searchTerm));
  }
  selectTrigger(index: number): void {
    if (this.selectedTriggerIndex !== index) this.selectedPart = null;
    this.selectedTriggerIndex = index;
  }
  selectedTrigger(): TriggerDto | undefined {
    return this.selectedTriggerIndex === null ? undefined : this.triggers[this.selectedTriggerIndex];
  }
  isKnownEvent(eventName: string): boolean {
    return this.eventOptions.some((option) => option.value === eventName);
  }
  eventVariables(eventName: string): string[] {
    return eventVariables(eventName);
  }
  selectedEventVariables(): string[] {
    const trigger = this.selectedTrigger();
    return trigger ? this.eventVariables(trigger.eventName) : [];
  }
  replaceTrigger(index: number, trigger: TriggerDto): void {
    this.emit(this.triggers.map((item, i) => i === index ? trigger : item));
  }
  addCondition(index: number, trigger: TriggerDto): void {
    this.selectedPart = { kind: 'condition', index: trigger.conditions.length };
    this.replaceTrigger(index, { ...trigger, conditions: [...trigger.conditions, { left: newExpression(), operator: 'Equal', right: newExpression() }] });
  }
  replaceCondition(index: number, trigger: TriggerDto, conditionIndex: number, condition: ExpressionConditionDto): void {
    this.replaceTrigger(index, { ...trigger, conditions: trigger.conditions.map((item, i) => i === conditionIndex ? condition : item) });
  }
  removeCondition(index: number, trigger: TriggerDto, conditionIndex: number): void {
    this.partRemoved('condition', conditionIndex);
    this.replaceTrigger(index, { ...trigger, conditions: trigger.conditions.filter((_, i) => i !== conditionIndex) });
  }
  moveCondition(index: number, trigger: TriggerDto, conditionIndex: number, offset: number): void {
    const target = conditionIndex + offset;
    if (target < 0 || target >= trigger.conditions.length) return;
    const conditions = [...trigger.conditions];
    [conditions[conditionIndex], conditions[target]] = [conditions[target], conditions[conditionIndex]];
    this.partMoved('condition', conditionIndex, target);
    this.replaceTrigger(index, { ...trigger, conditions });
  }
  operator(value: string): ComparisonOperatorDto {
    return comparisonOperatorOptions.find((option) => option.value === value)?.value ?? 'Equal';
  }
  addAction(index: number, trigger: TriggerDto): void {
    this.selectedPart = { kind: 'action', index: trigger.actions.length };
    this.replaceTrigger(index, { ...trigger, actions: [...trigger.actions, newDefaultMutation()] });
  }
  replaceAction(index: number, trigger: TriggerDto, actionIndex: number, action: MutationDto): void {
    this.replaceTrigger(index, { ...trigger, actions: trigger.actions.map((item, i) => i === actionIndex ? action : item) });
  }
  removeAction(index: number, trigger: TriggerDto, actionIndex: number): void {
    this.partRemoved('action', actionIndex);
    this.replaceTrigger(index, { ...trigger, actions: trigger.actions.filter((_, i) => i !== actionIndex) });
  }
  moveAction(index: number, trigger: TriggerDto, actionIndex: number, offset: number): void {
    const target = actionIndex + offset;
    if (target < 0 || target >= trigger.actions.length) return;
    const actions = [...trigger.actions];
    [actions[actionIndex], actions[target]] = [actions[target], actions[actionIndex]];
    this.partMoved('action', actionIndex, target);
    this.replaceTrigger(index, { ...trigger, actions });
  }
  selectPart(kind: 'condition' | 'action', index: number): void { this.selectedPart = { kind, index }; }
  private partRemoved(kind: 'condition' | 'action', index: number): void {
    if (this.selectedPart?.kind !== kind) return;
    if (this.selectedPart.index === index) this.selectedPart = null;
    else if (this.selectedPart.index > index) this.selectedPart = { kind, index: this.selectedPart.index - 1 };
  }
  private partMoved(kind: 'condition' | 'action', from: number, to: number): void {
    if (this.selectedPart?.kind !== kind) return;
    if (this.selectedPart.index === from) this.selectedPart = { kind, index: to };
    else if (this.selectedPart.index === to) this.selectedPart = { kind, index: from };
  }
  editCondition(trigger: TriggerDto, index: number, part: 'left' | 'operator' | 'right'): void {
    const condition = trigger.conditions[index];
    this.editPart(trigger, {
      title: part === 'operator' ? 'Comparison' : `${part === 'left' ? 'Left' : 'Right'} expression`,
      kind: part === 'operator' ? 'operator' : 'expression',
      value: condition[part], availableVariables: this.eventVariables(trigger.eventName),
    }, (value) => {
      if (part === 'operator') this.replaceCondition(this.selectedTriggerIndex!, trigger, index, { ...condition, operator: this.operator(value as string) });
      else this.replaceCondition(this.selectedTriggerIndex!, trigger, index, { ...condition, [part]: value as ExpressionDto });
    });
  }
  editAction(trigger: TriggerDto, index: number, part: string, kind: 'text' | 'expression' | 'actionType' | 'nestedActions', title: string): void {
    const action = trigger.actions[index];
    const value = kind === 'actionType' ? action.$type : kind === 'nestedActions' ? action :
      (action as unknown as Record<string, string | ExpressionDto>)[part];
    this.editPart(trigger, { title, kind, value, availableVariables: this.eventVariables(trigger.eventName) }, (result) => {
      const updated = kind === 'actionType' ? newMutation(result as MutationDto['$type']) :
        kind === 'nestedActions' ? result as MutationDto : { ...action, [part]: result };
      this.replaceAction(this.selectedTriggerIndex!, trigger, index, updated);
    });
  }
  private editPart(trigger: TriggerDto, data: TriggerPartDialogData, apply: (value: string | ExpressionDto | MutationDto) => void): void {
    if (this.readOnly) return;
    const triggerIndex = this.selectedTriggerIndex;
    this.dialog.open(TriggerPartDialog, { data }).afterClosed().subscribe((value: string | ExpressionDto | MutationDto | undefined) => {
      if (value !== undefined && !this.readOnly && this.selectedTriggerIndex === triggerIndex && this.selectedTrigger() === trigger) apply(value);
    });
  }
  private emit(triggers: TriggerDto[]): void { if (!this.readOnly) this.triggersChange.emit(triggers); }
}
