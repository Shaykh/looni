import { z } from 'zod';
import { messages } from '../messages/fr';

export function optionalText(max: number) {
  return z.string().trim().max(max, messages.validation.maxLength(max));
}

export function requiredText(max: number) {
  return optionalText(max).min(1, messages.validation.required);
}

export const websiteText = z
  .string()
  .trim()
  .refine((value) => value === '' || /^https?:\/\/[^\s/]+\S*$/.test(value), {
    message: messages.validation.website,
  });
