
import { test, expect } from '@playwright/test';

// TC_003 - Available Domains Verification
test('TC_003 - Available Domains should be visible', async ({ page }) => {

    await page.goto('/Default');

    const messageBox = page.getByPlaceholder('Type your message...');

    await messageBox.fill('hi');
    await messageBox.press('Enter');

    await expect(
        page.getByText('Available Domains', { exact: true })
    ).toBeVisible();

    console.log('TC_003 - Available Domains verified');

});

// TC_002 - Welcome Message Verification
test('TC_002 - Welcome message verification', async ({ page }) => {

    await page.goto('/Default');

    await expect(
        page.getByText(
            'Hello! Welcome to United Soft Tech. I am your AI Assistant. How can I help you today?'
        ).first()
    ).toBeVisible();

    console.log('TC_002 - Welcome message verified');

});

// TC_004 - IT Domain Selection
test('TC_004 - IT domain selection', async ({ page }) => {

    await page.goto('/Default');

    const messageBox = page.getByPlaceholder('Type your message...');

    await messageBox.fill('hi');
    await messageBox.press('Enter');

    await expect(
        page.getByText('Available Domains', { exact: true })
    ).toBeVisible();

    await page.getByRole('button', {
        name: 'IT',
        exact: true
    }).click();

    await expect(
        page.getByText('Select Your Learning Level', {
            exact: true
        })
    ).toBeVisible();

    console.log('TC_004 - IT domain selection verified');

});

// TC_005 - IT Infrastructure Domain Selection
test('TC_005 - IT Infrastructure domain selection', async ({ page }) => {

    await page.goto('/Default');

    const messageBox = page.getByPlaceholder('Type your message...');

    // Type greeting
    await messageBox.fill('hi');
    await messageBox.press('Enter');

    // Verify Available Domains
    await expect(
        page.getByText('Available Domains', { exact: true })
    ).toBeVisible();

    // Click IT Infrastructure
    await page.getByRole('button', {
        name: 'IT Infrastructure',
        exact: true
    }).click();

    // Verify Learning Level panel
    await expect(
        page.getByText('Select Your Learning Level', {
            exact: true
        })
    ).toBeVisible();

    console.log('TC_005 - IT Infrastructure domain selection verified');

});

test('TC_006 - Circuit domain selection', async ({ page }) => {

    await page.goto('/Default');

    const messageBox = page.getByPlaceholder('Type your message...');

    await messageBox.fill('hi');
    await messageBox.press('Enter');

    await expect(
        page.getByText('Available Domains', { exact: true })
    ).toBeVisible();

    await page.getByRole('button', {
        name: 'Circuit',
        exact: true
    }).click();

    await expect(
        page.getByText('Select Your Learning Level', {
            exact: true
        })
    ).toBeVisible();

    console.log('TC_006 - Circuit domain selection verified');

});

test('TC_007 - Mechanical domain selection', async ({ page }) => {

    await page.goto('/Default');

    const messageBox = page.getByPlaceholder('Type your message...');

    await messageBox.fill('hi');
    await messageBox.press('Enter');

    await expect(
        page.getByText('Available Domains', { exact: true })
    ).toBeVisible();

    await page.getByRole('button', {
        name: 'Mechanical',
        exact: true
    }).click();

    await expect(
        page.getByText('Select Your Learning Level', {
            exact: true
        })
    ).toBeVisible();

    console.log('TC_007 - Mechanical domain selection verified');

});

test('TC_008 - Civil domain selection', async ({ page }) => {

    await page.goto('/Default');

    const messageBox = page.getByPlaceholder('Type your message...');

    await messageBox.fill('hi');
    await messageBox.press('Enter');

    await expect(
        page.getByText('Available Domains', { exact: true })
    ).toBeVisible();

    await page.getByRole('button', {
        name: 'Civil',
        exact: true
    }).click();

    await expect(
        page.getByText('Select Your Learning Level', {
            exact: true
        })
    ).toBeVisible();

    console.log('TC_008 - Civil domain selection verified');

});

test('TC_009 - Beginner level selection', async ({ page }) => {

    await page.goto('/Default');

    const messageBox = page.getByPlaceholder('Type your message...');

    await messageBox.fill('hi');
    await messageBox.press('Enter');

    await page.getByRole('button', {
        name: 'IT',
        exact: true
    }).click();

    await expect(
        page.getByText('Select Your Learning Level', {
            exact: true
        })
    ).toBeVisible();

    await page.getByRole('button', {
        name: 'Beginner',
        exact: true
    }).click();

    console.log('TC_009 - Beginner level selection verified');

});

test('TC_010 - Moderate level selection', async ({ page }) => {

    await page.goto('/Default');

    const messageBox = page.getByPlaceholder('Type your message...');

    await messageBox.fill('hi');
    await messageBox.press('Enter');

    await page.getByRole('button', {
        name: 'IT',
        exact: true
    }).click();

    await expect(
        page.getByText('Select Your Learning Level', {
            exact: true
        })
    ).toBeVisible();

    await page.getByRole('button', {
        name: 'Moderate',
        exact: true
    }).click();

    console.log('TC_010 - Moderate level selection verified');

});

test('TC_011 - Advanced level selection', async ({ page }) => {

    await page.goto('/Default');

    const messageBox = page.getByPlaceholder('Type your message...');

    await messageBox.fill('hi');
    await messageBox.press('Enter');

    await page.getByRole('button', {
        name: 'IT',
        exact: true
    }).click();

    await expect(
        page.getByText('Select Your Learning Level', {
            exact: true
        })
    ).toBeVisible();

    await page.getByRole('button', {
        name: 'Advanced',
        exact: true
    }).click();

    console.log('TC_011 - Advanced level selection verified');

});


test('TC_012 - Course list display verification', async ({ page }) => {

    await page.goto('/Default');

    const messageBox = page.getByPlaceholder('Type your message...');

    await messageBox.fill('hi');
    await messageBox.press('Enter');

    await page.getByRole('button', {
        name: 'IT',
        exact: true
    }).click();

    await page.getByRole('button', {
        name: 'Beginner',
        exact: true
    }).click();

    // Verify course heading
    await expect(
        page.getByText('Beginner Level – Available Courses', {
            exact: true
        })
    ).toBeVisible();

    // Verify Java Programming course
    await expect(
        page.getByRole('button', {
            name: 'Java Programming',
            exact: true
        })
    ).toBeVisible();

    console.log('TC_012 - Course list display verified');

});


test('TC_013 - View Details functionality', async ({ page }) => {

    await page.goto('/Default');

    const messageBox = page.getByPlaceholder('Type your message...');

    await messageBox.fill('hi');
    await messageBox.press('Enter');

    await page.getByRole('button', {
        name: 'IT',
        exact: true
    }).click();

    await page.getByRole('button', {
        name: 'Beginner',
        exact: true
    }).click();

    await page.getByRole('button', {
        name: 'Java Programming',
        exact: true
    }).click();

    // Verify course details heading
    await expect(
        page.getByText('Java Programming', {
            exact: true
        }).last()
    ).toBeVisible();

    // Verify View Details
    await expect(
        page.getByText('View Details', {
            exact: true
        })
    ).toBeVisible();

    console.log('TC_013 - View Details functionality verified');

});

test('TC_014 - Enroll Now verification', async ({ page }) => {

    await page.goto('/Default');

    const messageBox = page.getByPlaceholder('Type your message...');

    await messageBox.fill('hi');
    await messageBox.press('Enter');

    await page.getByRole('button', {
        name: 'IT',
        exact: true
    }).click();

    await page.getByRole('button', {
        name: 'Beginner',
        exact: true
    }).click();

    await page.getByRole('button', {
        name: 'Java Programming',
        exact: true
    }).click();

    // Verify Java course details
    await expect(
        page.getByText('Java Programming', {
            exact: true
        }).last()
    ).toBeVisible();

    // Verify Enroll Now option
    await expect(
        page.getByText('Enroll Now', {
            exact: true
        })
    ).toBeVisible();

    console.log('TC_014 - Enroll Now verified');

});

test('TC_015 - Back to Courses functionality', async ({ page }) => {

    await page.goto('/Default');

    const messageBox = page.getByPlaceholder('Type your message...');

    await messageBox.fill('hi');
    await messageBox.press('Enter');

    await page.getByRole('button', {
        name: 'IT',
        exact: true
    }).click();

    await page.getByRole('button', {
        name: 'Beginner',
        exact: true
    }).click();

    await page.getByRole('button', {
        name: 'Java Programming',
        exact: true
    }).click();

    // Click Back to Courses
    await page.getByText('Back to Courses', {
        exact: true
    }).click();

    // Verify course list is displayed again
    await expect(
        page.getByText('Java Programming', {
            exact: true
        }).first()
    ).toBeVisible();

    console.log('TC_015 - Back to Courses verified');

});

test('TC_016 - Change Level functionality', async ({ page }) => {

    await page.goto('/Default');

    const messageBox = page.getByPlaceholder('Type your message...');

    await messageBox.fill('hi');
    await messageBox.press('Enter');

    await page.getByRole('button', {
        name: 'IT',
        exact: true
    }).click();

    await page.getByRole('button', {
        name: 'Beginner',
        exact: true
    }).click();

    await page.getByRole('button', {
        name: 'Java Programming',
        exact: true
    }).click();

    // Click Change Level
    await page.getByText('Change Level', {
        exact: true
    }).click();

    // Verify learning level panel
    await expect(
        page.getByText('Select Your Learning Level', {
            exact: true
        })
    ).toBeVisible();

    console.log('TC_016 - Change Level verified');

});

test('TC_017 - Enquiry functionality', async ({ page }) => {

    await page.goto('/Default');

    // Click Enquiry button
    await page.getByRole('button', {
        name: 'Enquiry',
        exact: true
    }).click();

    // Verify chatbot message box
    await expect(
        page.getByPlaceholder('Type your message...')
    ).toBeVisible();

    console.log('TC_017 - Enquiry functionality verified');

});

test('TC_018 - Chatbot message input verification', async ({ page }) => {

    await page.goto('/Default');

    const messageBox = page.getByPlaceholder('Type your message...');

    // Enter a sample message
    await messageBox.fill('I want to know about Java course');

    // Verify entered message
    await expect(messageBox).toHaveValue(
        'I want to know about Java course'
    );

    console.log('TC_018 - Chatbot message input verified');

});

test('TC_019 - Empty message input validation', async ({ page }) => {

    await page.goto('/Default');

    const messageBox = page.getByPlaceholder('Type your message...');

    // Keep message box empty
    await messageBox.fill('');

    // Verify empty input
    await expect(messageBox).toHaveValue('');

    console.log('TC_019 - Empty message input validation verified');

});

test('TC_020 - Microphone button visibility', async ({ page }) => {

    await page.goto('/Default');

    // Verify microphone button is visible
    await expect(
        page.getByRole('button', {
            name: /microphone|voice|speech/i
        })
    ).toBeVisible();

    console.log('TC_020 - Microphone button verified');

});


test('TC_021 - Microphone listening state', async ({ page }) => {

    await page.addInitScript(() => {

        class MockSpeechRecognition {
            start() {
                if (this.onstart) {
                    this.onstart();
                }
            }

            stop() { }

            addEventListener(event, callback) {
                if (event === 'start') {
                    this.onstart = callback;
                }
            }
        }

        window.SpeechRecognition = MockSpeechRecognition;
        window.webkitSpeechRecognition = MockSpeechRecognition;

    });

    await page.goto('/Default');

    await page.getByRole('button', {
        name: /microphone|voice|speech/i
    }).click();

    await expect(
        page.getByText('Listening...', { exact: true })
    ).toBeVisible();

    console.log('TC_021 - Microphone listening state verified');

});



test('TC_022 - Empty message submission validation', async ({ page }) => {

    await page.goto('/Default');

    const messageBox = page.getByPlaceholder('Type your message...');

    await messageBox.fill('');

    await messageBox.press('Enter');

    // Verify textbox remains empty
    await expect(messageBox).toHaveValue('');

    console.log('TC_022 - Empty message validation verified');

});
