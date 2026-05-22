using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using BankingMvcApp.Data;
using BankingMvcApp.Models;
using Microsoft.EntityFrameworkCore;

namespace BankingMvcApp.Controllers;

public class BankAccountsController(ApplicationDbContext context, UserManager<IdentityUser> userManager, BankingService bankingService) : Controller
{
    public async Task<IActionResult> Index()
    {
        var userId = userManager.GetUserId(User);

        var account = await context.BankAccounts
            .Include(a => a.SentTransactions)
            .Include(a => a.ReceivedTransactions)
            .AsSplitQuery()
            .FirstOrDefaultAsync(a => a.UserId == userId);

        return View(account);
    }

    [HttpPost]
    public async Task<IActionResult> Create()
    {
        var userId = userManager.GetUserId(User);

        if (await context.BankAccounts.AnyAsync(a => a.UserId == userId))
            return RedirectToAction(nameof(Index));

        string accountId;
        do
        {
            accountId = new Random().Next(1000000000, 2000000000).ToString();
        } while (context.BankAccounts.Any(a => a.AccountNumber == accountId));
        var account = new BankAccount
        {
            AccountNumber = accountId,
            UserId = userId,
            Balance = 500m
        };

        await context.BankAccounts.AddAsync(account);
        await context.SaveChangesAsync();

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Deposit(decimal amount)
    {
        var userId = userManager.GetUserId(User);
        var account = await context.BankAccounts.FirstOrDefaultAsync(a => a.UserId == userId);

        if (account == null || amount < 0) return BadRequest();

        account.Balance += amount;
        await context.Transactions.AddAsync(new Transaction
        {
            Id = Guid.NewGuid(),
            DestinationAccountId = account.AccountNumber,
            SourceAccountId = account.AccountNumber,
            Amount = amount,
            Type = TransactionType.Deposit
        });

        try
        {
            await context.SaveChangesAsync();
            TempData["Message"] = $"Sucessfully deposited {amount}";
        }
        catch (DbUpdateConcurrencyException)
        {
            TempData["ErrorMessage"] = $"Your account state was modified during process. Please try again.";
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Transfer(string destId, decimal amount)
    {
        var userId = userManager.GetUserId(User);
        var account = await context.BankAccounts.FirstOrDefaultAsync(a => a.UserId == userId);

        if (account == null) return NotFound();

        bool success = await bankingService.TransferFundsAsync(account.AccountNumber, destId, amount);

        if (success)
            TempData["Message"] = $"Transfer Successful";
        else
            TempData["ErrorMessage"] = $"Transfer Failed. Check your balance or network";

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Withdraw(decimal amount)
    {
        var userId = userManager.GetUserId(User);
        var account = await context.BankAccounts.FirstOrDefaultAsync(a => a.UserId == userId);

        if (account == null || amount < 0)
        {
            TempData["ErrorMessage"] = $"The specified account does not exist or the amount is less than zero";
            return RedirectToAction(nameof(Index));
        }

        if (account.Balance < amount)
        {
            TempData["ErrorMessage"] = $"amount specified is more than account balance";
            return RedirectToAction(nameof(Index));
        }
        else
        {
            account.Balance -= amount;
        }

        await context.Transactions.AddAsync(
            new Transaction
            {
                Id = Guid.NewGuid(),
                DestinationAccountId = account.AccountNumber,
                SourceAccountId = account.AccountNumber,
                Amount = amount,
                Type = TransactionType.Withdrawal
            }
        );

        try
        {
            await context.SaveChangesAsync();
            TempData["Message"] = $"Sucessfully withdraw {amount}";
        }
        catch (DbUpdateConcurrencyException)
        {
            TempData["ErrorMessage"] = $"Your account state was modified during process. Please try again.";
        }

        return RedirectToAction(nameof(Index));


    }
}