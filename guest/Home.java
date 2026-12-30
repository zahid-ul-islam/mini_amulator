package app.litedroid.home;

import android.app.Activity;
import android.content.*;
import android.content.pm.*;
import android.view.*;
import android.widget.*;
import java.util.*;

public class Home extends Activity {
    int dp(int value) {return Math.round(getResources().getDisplayMetrics().density*value);}
    @Override protected void onResume() {
        super.onResume();
        ScrollView scroll = new ScrollView(this);
        scroll.setBackgroundColor(0xff10151c);
        LinearLayout box = new LinearLayout(this);
        box.setOrientation(LinearLayout.VERTICAL);
        box.setPadding(dp(24),dp(24),dp(24),dp(24));
        TextView title = new TextView(this);
        title.setText("LiteDroid");
        title.setTextSize(26);
        title.setTextColor(0xff74ebcf);
        box.addView(title);
        TextView note = new TextView(this);
        note.setText("Install APKs from the Windows player");
        note.setPadding(0,dp(4),0,dp(16));
        note.setTextColor(0xffacbbcc);
        box.addView(note);
        PackageManager pm = getPackageManager();
        List<ResolveInfo> items = pm.queryIntentActivities(new Intent(Intent.ACTION_MAIN).addCategory(Intent.CATEGORY_LAUNCHER),0);
        Collections.sort(items,new ResolveInfo.DisplayNameComparator(pm));
        for(ResolveInfo item : items) {
            if((item.activityInfo.applicationInfo.flags & ApplicationInfo.FLAG_SYSTEM)!=0) continue;
            Button button = new Button(this);
            button.setText(item.loadLabel(pm));
            button.setAllCaps(false);
            button.setGravity(Gravity.START|Gravity.CENTER_VERTICAL);
            button.setPadding(dp(16),0,dp(16),0);
            button.setOnClickListener(v -> {
                try {startActivity(Intent.makeMainActivity(new ComponentName(item.activityInfo.packageName,item.activityInfo.name)));}
                catch(ActivityNotFoundException | SecurityException e) { Toast.makeText(this,"Cannot open this app",Toast.LENGTH_SHORT).show(); }
            });
            box.addView(button,-1,dp(58));
        }
        scroll.addView(box);
        setContentView(scroll);
    }
    @Override public void onBackPressed() {}
}
