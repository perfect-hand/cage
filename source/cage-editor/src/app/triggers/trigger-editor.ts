import { ChangeDetectionStrategy, Component, EventEmitter, Input, OnChanges, Output } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatTooltipModule } from '@angular/material/tooltip';
import { ExpressionEditor } from './expression-editor';
import { MutationEditor } from './mutation-editor';
import { ExpressionConditionDto, TriggerDto, newExpression } from './trigger-model';
import { ComparisonOperatorDto, comparisonOperatorOptions } from './comparison-operator-model';
import { eventVariables, gameEventOptions, newDefaultEventName } from './game-event-model';
import { MutationDto, newDefaultMutation } from './mutations-model';

/**
 * Controlled editor: the host owns persistence and feeds each emitted value back
 * through `triggers`. No input objects are mutated.
 */
@Component({
  selector: 'trigger-editor',
  imports: [ExpressionEditor, MutationEditor, MatButtonModule, MatIconModule, MatTooltipModule],
  templateUrl: './trigger-editor.html',
  styleUrl: './trigger-editor.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TriggerEditor implements OnChanges {
  @Input() triggers: TriggerDto[] = [];
  @Input() readOnly = false;
  @Output() readonly triggersChange = new EventEmitter<TriggerDto[]>();
  @Output() readonly saveTrigger = new EventEmitter<number>();
  @Output() readonly deleteTrigger = new EventEmitter<number>();
  selectedTriggerIndex: number | null = null;
  searchTerm = '';
  readonly eventOptions = gameEventOptions;
  readonly comparisonOptions = comparisonOperatorOptions;

  ngOnChanges(): void {
    if (this.selectedTriggerIndex === null && this.triggers.length) {
      this.selectedTriggerIndex = 0;
    } else if (this.selectedTriggerIndex !== null && this.selectedTriggerIndex >= this.triggers.length) {
      this.selectedTriggerIndex = this.triggers.length ? this.triggers.length - 1 : null;
    }
  }

  addTrigger(): void {
    this.selectedTriggerIndex = this.triggers.length;
    this.emit([...this.triggers, { name: 'New trigger', eventName: newDefaultEventName(), conditions: [], actions: [] }]);
  }
  filteredTriggers(): { trigger: TriggerDto; index: number }[] {
    const searchTerm = this.searchTerm.trim().toLowerCase();
    return this.triggers.map((trigger, index) => ({ trigger, index }))
      .filter(({ trigger }) => trigger.name.toLowerCase().includes(searchTerm));
  }
  selectTrigger(index: number): void { this.selectedTriggerIndex = index; }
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
    this.replaceTrigger(index, { ...trigger, conditions: [...trigger.conditions, { left: newExpression(), operator: 'Equal', right: newExpression() }] });
  }
  replaceCondition(index: number, trigger: TriggerDto, conditionIndex: number, condition: ExpressionConditionDto): void {
    this.replaceTrigger(index, { ...trigger, conditions: trigger.conditions.map((item, i) => i === conditionIndex ? condition : item) });
  }
  removeCondition(index: number, trigger: TriggerDto, conditionIndex: number): void {
    this.replaceTrigger(index, { ...trigger, conditions: trigger.conditions.filter((_, i) => i !== conditionIndex) });
  }
  moveCondition(index: number, trigger: TriggerDto, conditionIndex: number, offset: number): void {
    const target = conditionIndex + offset;
    if (target < 0 || target >= trigger.conditions.length) return;
    const conditions = [...trigger.conditions];
    [conditions[conditionIndex], conditions[target]] = [conditions[target], conditions[conditionIndex]];
    this.replaceTrigger(index, { ...trigger, conditions });
  }
  operator(value: string): ComparisonOperatorDto {
    return comparisonOperatorOptions.find((option) => option.value === value)?.value ?? 'Equal';
  }
  addAction(index: number, trigger: TriggerDto): void {
    this.replaceTrigger(index, { ...trigger, actions: [...trigger.actions, newDefaultMutation()] });
  }
  replaceAction(index: number, trigger: TriggerDto, actionIndex: number, action: MutationDto): void {
    this.replaceTrigger(index, { ...trigger, actions: trigger.actions.map((item, i) => i === actionIndex ? action : item) });
  }
  removeAction(index: number, trigger: TriggerDto, actionIndex: number): void {
    this.replaceTrigger(index, { ...trigger, actions: trigger.actions.filter((_, i) => i !== actionIndex) });
  }
  moveAction(index: number, trigger: TriggerDto, actionIndex: number, offset: number): void {
    const target = actionIndex + offset;
    if (target < 0 || target >= trigger.actions.length) return;
    const actions = [...trigger.actions];
    [actions[actionIndex], actions[target]] = [actions[target], actions[actionIndex]];
    this.replaceTrigger(index, { ...trigger, actions });
  }
  private emit(triggers: TriggerDto[]): void { if (!this.readOnly) this.triggersChange.emit(triggers); }
}
