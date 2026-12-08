import { ChangeDetectionStrategy, Component, EventEmitter, Input, Output } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { ExpressionEditor } from './expression-editor';
import { MutationEditor } from './mutation-editor';
import { ComparisonOperatorDto, ExpressionConditionDto, MutationDto, TriggerDto, newExpression, newMutation } from './trigger-model';

/**
 * Controlled editor: the host owns persistence and feeds each emitted value back
 * through `triggers`. No input objects are mutated.
 */
@Component({
  selector: 'trigger-editor',
  imports: [ExpressionEditor, MutationEditor, MatButtonModule],
  templateUrl: './trigger-editor.html',
  styleUrl: './trigger-editor.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TriggerEditor {
  @Input() triggers: TriggerDto[] = [];
  @Input() readOnly = false;
  @Output() readonly triggersChange = new EventEmitter<TriggerDto[]>();

  addTrigger(): void { this.emit([...this.triggers, { order: this.triggers.length, eventName: 'MatchInitializationEvent', conditions: [], actions: [] }]); }
  replaceTrigger(index: number, trigger: TriggerDto): void {
    this.emit(this.triggers.map((item, i) => i === index ? trigger : item));
  }
  removeTrigger(index: number): void { this.emit(this.triggers.filter((_, i) => i !== index)); }
  moveTrigger(index: number, offset: number): void {
    const target = index + offset;
    if (target < 0 || target >= this.triggers.length) return;
    const triggers = [...this.triggers];
    [triggers[index], triggers[target]] = [triggers[target], triggers[index]];
    this.emit(triggers);
  }
  addCondition(index: number, trigger: TriggerDto): void {
    this.replaceTrigger(index, { ...trigger, conditions: [...trigger.conditions, { left: newExpression(), operator: 0, right: newExpression() }] });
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
  operator(value: string): ComparisonOperatorDto { return Number(value) as ComparisonOperatorDto; }
  addAction(index: number, trigger: TriggerDto): void {
    this.replaceTrigger(index, { ...trigger, actions: [...trigger.actions, newMutation('SetIntegerAttributeMutation')] });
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
