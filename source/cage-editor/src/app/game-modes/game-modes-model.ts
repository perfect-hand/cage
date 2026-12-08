import { TriggerDto } from '../triggers/trigger-model';

export interface GameModeDto {
  id: string;
  name: string;
  triggers: TriggerDto[];
}

export interface GameModeRequestDto {
  name: string;
  triggers?: TriggerDto[];
}
